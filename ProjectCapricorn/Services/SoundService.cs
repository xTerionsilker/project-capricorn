using System.IO;
using System.Windows;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace ProjectCapricorn.Services;

public enum SoundEffect
{
    ArriveLightning,
    DepartLightning,
    WakePing,
    CmdOk,
    CmdError,
    GlitchBurst,
    BubbleBlip,
    UiOpen,
    UiClose,
    UiClick,
    UiTick,
    StartupBoot,
    ShutdownPowerOff,
    TabSwitch
}

public sealed class SoundService : IDisposable
{
    public const float DefaultTargetRms = 0.18f;
    public const float DefaultMaxPeak = 0.90f;
    private const float VolumeCurveExponent = 1.6f;

    private static readonly Dictionary<SoundEffect, string[]> ResourcePaths = new()
    {
        [SoundEffect.ArriveLightning] = ["Assets/Sounds/arrive_lightning.wav"],
        [SoundEffect.DepartLightning] = ["Assets/Sounds/depart_lightning.wav"],
        [SoundEffect.WakePing] = ["Assets/Sounds/wake_ping.wav", "Assets/Sounds/wake_ping_2.wav", "Assets/Sounds/wake_ping_3.wav"],
        [SoundEffect.CmdOk] = ["Assets/Sounds/cmd_ok.wav", "Assets/Sounds/cmd_ok_2.wav", "Assets/Sounds/cmd_ok_3.wav"],
        [SoundEffect.CmdError] = ["Assets/Sounds/cmd_error.wav"],
        [SoundEffect.GlitchBurst] = ["Assets/Sounds/glitch_burst.wav", "Assets/Sounds/glitch_burst_2.wav", "Assets/Sounds/glitch_burst_3.wav"],
        [SoundEffect.BubbleBlip] = ["Assets/Sounds/bubble_blip.wav", "Assets/Sounds/bubble_blip_2.wav", "Assets/Sounds/bubble_blip_3.wav"],
        [SoundEffect.UiOpen] = ["Assets/Sounds/ui_open.wav"],
        [SoundEffect.UiClose] = ["Assets/Sounds/ui_close.wav"],
        [SoundEffect.UiClick] = ["Assets/Sounds/ui_click.wav", "Assets/Sounds/ui_click_2.wav"],
        [SoundEffect.UiTick] = ["Assets/Sounds/ui_tick.wav", "Assets/Sounds/ui_tick_2.wav"],
        [SoundEffect.StartupBoot] = ["Assets/Sounds/startup_boot.wav"],
        [SoundEffect.ShutdownPowerOff] = ["Assets/Sounds/shutdown_poweroff.wav"],
        [SoundEffect.TabSwitch] = ["Assets/Sounds/tab_switch.wav"]
    };

    private readonly Dictionary<SoundEffect, List<float[]>> _cachedSounds = new();
    private readonly MixingSampleProvider? _mixer;
    private readonly WaveOut? _outputDevice;
    private readonly WaveFormat _mixerFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
    private bool _disposed;

    public bool IsEnabled { get; set; } = true;
    public double Volume { get; set; } = 0.7;

    public SoundService()
    {
        try
        {
            _mixer = new MixingSampleProvider(_mixerFormat) { ReadFully = true };
            _outputDevice = new WaveOut();
            _outputDevice.Init(_mixer);
            _outputDevice.Play();
            PreloadSounds();
        }
        catch
        {
            _outputDevice?.Dispose();
            _outputDevice = null;
            _mixer = null;
        }
    }

    private void PreloadSounds()
    {
        foreach (var (effect, relativePaths) in ResourcePaths)
        {
            var variants = new List<float[]>(relativePaths.Length);
            foreach (string relativePath in relativePaths)
            {
                var uri = new Uri($"pack://application:,,,/{relativePath}", UriKind.Absolute);
                var resourceInfo = Application.GetResourceStream(uri);
                if (resourceInfo?.Stream == null) continue;

                using var stream = resourceInfo.Stream;
                using var reader = new WaveFileReader(stream);
                ISampleProvider sampleProvider = reader.ToSampleProvider();
                if (sampleProvider.WaveFormat.SampleRate != _mixerFormat.SampleRate)
                {
                    sampleProvider = new WdlResamplingSampleProvider(sampleProvider, _mixerFormat.SampleRate);
                }

                var buffer = new float[_mixerFormat.SampleRate];
                var allSamples = new List<float>();
                int read;
                while ((read = sampleProvider.Read(buffer)) > 0)
                {
                    for (int i = 0; i < read; i++) allSamples.Add(buffer[i]);
                }

                float[] samples = allSamples.ToArray();
                NormalizeSamples(samples);
                if (samples.Length > 0) variants.Add(samples);
            }

            if (variants.Count > 0) _cachedSounds[effect] = variants;
        }
    }

    public void Play(SoundEffect effect)
    {
        if (_disposed || !IsEnabled || Volume <= 0.001 || _mixer == null) return;
        if (!_cachedSounds.TryGetValue(effect, out var variants) || variants.Count == 0) return;

        float[] samples = variants[PickVariantIndex(variants.Count)];
        float vol = MapPerceptualVolume(Volume);
        _mixer.AddMixerInput(new CachedSoundSampleProvider(samples, _mixerFormat, vol));
    }

    public static int PickVariantIndex(int variantCount, Random? rand = null) =>
        variantCount <= 1 ? 0 : (rand ?? Random.Shared).Next(variantCount);

    public static float MapPerceptualVolume(double volume)
    {
        float clamped = (float)Math.Clamp(volume, 0.0, 1.0);
        return clamped <= 0f ? 0f : MathF.Pow(clamped, VolumeCurveExponent);
    }

    public static void NormalizeSamples(
        float[] samples,
        float targetRms = DefaultTargetRms,
        float maxPeak = DefaultMaxPeak)
    {
        if (samples.Length == 0 || targetRms <= 0f || maxPeak <= 0f) return;

        double sumSquares = 0;
        float peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            float abs = MathF.Abs(samples[i]);
            if (abs > peak) peak = abs;
            sumSquares += (double)samples[i] * samples[i];
        }

        float rms = (float)Math.Sqrt(sumSquares / samples.Length);
        if (rms <= 1e-6f || peak <= 1e-6f) return;

        float gain = Math.Min(targetRms / rms, maxPeak / peak);
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] *= gain;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _outputDevice?.Stop();
        _outputDevice?.Dispose();
    }

    private sealed class CachedSoundSampleProvider(float[] samples, WaveFormat waveFormat, float volume) : ISampleProvider
    {
        private int _position;
        public WaveFormat WaveFormat { get; } = waveFormat;

        public int Read(Span<float> buffer)
        {
            int available = samples.Length - _position;
            int toCopy = Math.Min(available, buffer.Length);
            for (int i = 0; i < toCopy; i++)
            {
                buffer[i] = samples[_position + i] * volume;
            }
            _position += toCopy;
            return toCopy;
        }
    }
}
