using System.IO;
using System.Text;
using NAudio.Wave;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SoundServiceTests
{
    [Fact]
    public void NormalizeSamples_ScalesQuietAndLoudSignalsToTargetRms()
    {
        float[] quiet = [0.05f, -0.05f, 0.05f, -0.05f];
        float[] loud = [0.60f, -0.60f, 0.60f, -0.60f];

        SoundService.NormalizeSamples(quiet, targetRms: 0.18f, maxPeak: 0.90f);
        SoundService.NormalizeSamples(loud, targetRms: 0.18f, maxPeak: 0.90f);

        Assert.Equal(0.18f, MathF.Abs(quiet[0]), precision: 4);
        Assert.Equal(0.18f, MathF.Abs(loud[0]), precision: 4);
    }

    [Fact]
    public void NormalizeSamples_CapsGainToPreventPeakClipping()
    {
        // Один высокий пик и тихий хвост -> усиление ограничено потолком MaxPeak
        float[] spiky = [0.50f, 0.01f, -0.01f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f];

        SoundService.NormalizeSamples(spiky, targetRms: 0.50f, maxPeak: 0.90f);

        float peak = spiky.Max(MathF.Abs);
        Assert.True(peak <= 0.9001f);
        Assert.Equal(0.90f, peak, precision: 4);
    }

    [Fact]
    public void NormalizeSamples_HandlesEmptyAndSilentArraysSafely()
    {
        float[] empty = [];
        float[] silence = [0f, 0f, 0f];

        SoundService.NormalizeSamples(empty);
        SoundService.NormalizeSamples(silence);

        Assert.Empty(empty);
        Assert.All(silence, s => Assert.Equal(0f, s));
    }

    [Fact]
    public void MapPerceptualVolume_IsMonotonicAndBounded()
    {
        Assert.Equal(0f, SoundService.MapPerceptualVolume(-0.5));
        Assert.Equal(0f, SoundService.MapPerceptualVolume(0.0));
        Assert.Equal(1f, SoundService.MapPerceptualVolume(1.5));

        float at20 = SoundService.MapPerceptualVolume(0.2);
        float at50 = SoundService.MapPerceptualVolume(0.5);
        float at100 = SoundService.MapPerceptualVolume(1.0);

        Assert.True(at20 < 0.2f);
        Assert.True(at20 < at50 && at50 < at100);
        Assert.Equal(1f, at100, precision: 4);
    }

    [Fact]
    public void PickVariantIndex_ReturnsZeroForSingleOrEmptyAndValidIndexForMultiple()
    {
        Assert.Equal(0, SoundService.PickVariantIndex(0));
        Assert.Equal(0, SoundService.PickVariantIndex(1));

        var rng = new Random(123);
        for (int i = 0; i < 20; i++)
        {
            int idx = SoundService.PickVariantIndex(3, rng);
            Assert.InRange(idx, 0, 2);
        }
    }

    [Fact]
    public void BuiltInResourcePaths_EveryEffectHasBetweenThreeAndFiveVariants()
    {
        foreach (SoundEffect effect in Enum.GetValues<SoundEffect>())
        {
            Assert.True(
                SoundService.BuiltInResourcePaths.TryGetValue(effect, out var paths),
                $"Missing resource paths for {effect}");
            Assert.InRange(paths!.Length, 3, 5);
        }

        var allPaths = SoundService.BuiltInResourcePaths.Values.SelectMany(p => p).ToList();
        Assert.Equal(allPaths.Count, allPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(allPaths, path => Assert.EndsWith(".wav", path, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuiltInSoundFiles_ExistAndAreNonSilentMono16BitWav()
    {
        foreach (var (effect, paths) in SoundService.BuiltInResourcePaths)
        {
            foreach (string relativePath in paths)
            {
                string fullPath = FindRepoFile(relativePath);
                Assert.True(File.Exists(fullPath), $"Sound file for {effect} not found: {fullPath}");

                byte[] bytes = File.ReadAllBytes(fullPath);
                Assert.True(bytes.Length > 1000, $"Sound file too small: {relativePath}");
                Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
                Assert.Equal(1, BitConverter.ToInt16(bytes, 22)); // mono
                Assert.Equal(44100, BitConverter.ToInt32(bytes, 24));
                Assert.Equal(16, BitConverter.ToInt16(bytes, 34));

                long sumSquares = 0;
                int peak = 0;
                int samples = 0;
                for (int i = 44; i + 1 < bytes.Length; i += 2)
                {
                    short sample = BitConverter.ToInt16(bytes, i);
                    sumSquares += (long)sample * sample;
                    peak = Math.Max(peak, Math.Abs((int)sample));
                    samples++;
                }

                Assert.True(samples > 0, $"No PCM samples in {relativePath}");
                Assert.True(peak > 1000, $"Sound file looks silent (peak) : {relativePath}");
                double rms = Math.Sqrt((double)sumSquares / samples) / short.MaxValue;
                Assert.True(rms > 0.02, $"Sound file looks silent (rms {rms:F3}): {relativePath}");
            }
        }
    }

    private static string FindRepoFile(string relativePath)
    {
        // Тесты запускаются из bin/, поднимаемся до корня репозитория.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 10 && dir != null; depth++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "ProjectCapricorn", relativePath);
            if (File.Exists(candidate)) return candidate;
            string direct = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(direct)) return direct;
        }

        return Path.Combine(AppContext.BaseDirectory, relativePath);
    }

    [Fact]
    public void PickVariantIndex_WithLastIndex_NeverRepeatsBackToBack()
    {
        var rng = new Random(42);
        int last = 0;
        for (int i = 0; i < 50; i++)
        {
            int next = SoundService.PickVariantIndex(3, last, rng);
            Assert.InRange(next, 0, 2);
            Assert.NotEqual(last, next);
            last = next;
        }
    }

    [Fact]
    public void Play_WhileOutputHealthy_DoesNotRecreateIt()
    {
        var players = new List<FakeWavePlayer>();
        using var service = CreateServiceWithFakeOutput(players);

        service.Play(SoundEffect.UiClick);
        service.Play(SoundEffect.UiClick);

        Assert.Single(players);
        Assert.False(players[0].Disposed);
        Assert.Equal(PlaybackState.Playing, players[0].PlaybackState);
    }

    [Fact]
    public void Play_AfterOutputDeviceLoss_RestartsOutputOnCurrentDevice()
    {
        var players = new List<FakeWavePlayer>();
        using var service = CreateServiceWithFakeOutput(players);
        service.Play(SoundEffect.UiClick);

        // Наушники выключили/включили: старый поток умер сам.
        players[0].SimulateDeviceLoss();
        service.Play(SoundEffect.UiClick);

        Assert.Equal(2, players.Count);
        Assert.True(players[0].Disposed);
        Assert.Equal(PlaybackState.Playing, players[1].PlaybackState);
    }

    [Fact]
    public void Play_AfterDefaultDeviceChangeSignal_RestartsOutputEvenWhileStillPlaying()
    {
        var players = new List<FakeWavePlayer>();
        using var service = CreateServiceWithFakeOutput(players);
        service.Play(SoundEffect.UiClick);

        // Дефолтное устройство вывода сменилось (уведомление ОС), поток ещё числится Playing.
        service.RequestOutputRestart();
        service.Play(SoundEffect.UiClick);

        Assert.Equal(2, players.Count);
        Assert.True(players[0].Disposed);
        Assert.Equal(PlaybackState.Playing, players[1].PlaybackState);
    }

    [Fact]
    public void PlaybackStoppedFromReplacedOutput_DoesNotRestartHealthyOutputAgain()
    {
        var players = new List<FakeWavePlayer>();
        using var service = CreateServiceWithFakeOutput(players);
        service.Play(SoundEffect.UiClick);
        players[0].SimulateDeviceLoss();
        service.Play(SoundEffect.UiClick);
        Assert.Equal(2, players.Count);

        // Позднее событие уже заменённого устройства не должно сбрасывать здоровый поток.
        players[0].SimulateDeviceLoss();
        service.Play(SoundEffect.UiClick);

        Assert.Equal(2, players.Count);
        Assert.False(players[1].Disposed);
    }

    [Fact]
    public void Play_WhenOutputCreationFails_DoesNotThrowAndRetriesOnNextPlay()
    {
        var players = new List<FakeWavePlayer>();
        bool failCreation = false;
        using var service = CreateServiceWithFakeOutput(players, () => failCreation);
        service.Play(SoundEffect.UiClick);
        Assert.Single(players);

        failCreation = true;
        players[0].SimulateDeviceLoss();
        service.Play(SoundEffect.UiClick);

        Assert.Single(players);

        failCreation = false;
        service.Play(SoundEffect.UiClick);

        Assert.Equal(2, players.Count);
        Assert.Equal(PlaybackState.Playing, players[1].PlaybackState);
    }

    [Fact]
    public void Constructor_WhenNoOutputDeviceAtStartup_RecoversWhenDeviceAppears()
    {
        var players = new List<FakeWavePlayer>();
        bool failCreation = true;
        using var service = CreateServiceWithFakeOutput(players, () => failCreation);
        Assert.Empty(players);

        service.Play(SoundEffect.UiClick);
        Assert.Empty(players);

        failCreation = false;
        service.Play(SoundEffect.UiClick);

        Assert.Single(players);
        Assert.Equal(PlaybackState.Playing, players[0].PlaybackState);
    }

    [Fact]
    public void Play_AfterDispose_DoesNotRecreateOutput()
    {
        var players = new List<FakeWavePlayer>();
        var service = CreateServiceWithFakeOutput(players);
        service.Play(SoundEffect.UiClick);
        service.Dispose();

        service.Play(SoundEffect.UiClick);

        Assert.Single(players);
        Assert.True(players[0].Disposed);
    }

    private static SoundService CreateServiceWithFakeOutput(
        List<FakeWavePlayer> players,
        Func<bool>? failCreation = null)
    {
        return new SoundService(
            relativePath => relativePath.Contains("ui_click", StringComparison.OrdinalIgnoreCase)
                ? CreateTinyWavStream()
                : null,
            () =>
            {
                if (failCreation?.Invoke() == true)
                {
                    throw new InvalidOperationException("no audio device");
                }

                var player = new FakeWavePlayer();
                players.Add(player);
                return player;
            },
            observeDeviceChanges: false);
    }

    private static MemoryStream CreateTinyWavStream()
    {
        const int sampleRate = 44100;
        const int sampleCount = 200;
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + sampleCount * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2); // block align
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(sampleCount * 2);
            for (int i = 0; i < sampleCount; i++)
            {
                writer.Write((short)(short.MaxValue / 4));
            }
        }

        stream.Position = 0;
        return stream;
    }

    private sealed class FakeWavePlayer : IWavePlayer
    {
        public PlaybackState PlaybackState { get; private set; } = PlaybackState.Stopped;
        public float Volume { get; set; } = 1f;
        public WaveFormat OutputWaveFormat { get; private set; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
        public bool Disposed { get; private set; }

        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public void Init(IWaveProvider waveProvider) => OutputWaveFormat = waveProvider.WaveFormat;

        public void Play() => PlaybackState = PlaybackState.Playing;

        public void Pause() => PlaybackState = PlaybackState.Paused;

        public void Stop() => PlaybackState = PlaybackState.Stopped;

        public void Dispose()
        {
            Disposed = true;
            PlaybackState = PlaybackState.Stopped;
        }

        public void SimulateDeviceLoss()
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs(new InvalidOperationException("device removed")));
        }
    }
}
