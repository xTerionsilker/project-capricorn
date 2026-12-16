using System.Buffers;
using System.Collections.Frozen;
using System.IO;
using NAudio.CoreAudioApi;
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

public interface ISoundPlayer : IDisposable
{
    bool IsEnabled { get; set; }
    double Volume { get; set; }
    void Play(SoundEffect effect);
}

public sealed class SoundService : ISoundPlayer
{
    public const float DefaultTargetRms = 0.18f;
    public const float DefaultMaxPeak = 0.90f;
    private const float VolumeCurveExponent = 1.6f;

    private static readonly FrozenDictionary<SoundEffect, string[]> ResourcePaths =
        new Dictionary<SoundEffect, string[]>
    {
        [SoundEffect.ArriveLightning] = ["Assets/Sounds/arrive_lightning.wav", "Assets/Sounds/arrive_lightning_2.wav", "Assets/Sounds/arrive_lightning_3.wav", "Assets/Sounds/arrive_lightning_4.wav"],
        [SoundEffect.DepartLightning] = ["Assets/Sounds/depart_lightning.wav", "Assets/Sounds/depart_lightning_2.wav", "Assets/Sounds/depart_lightning_3.wav", "Assets/Sounds/depart_lightning_4.wav"],
        [SoundEffect.WakePing] = ["Assets/Sounds/wake_ping.wav", "Assets/Sounds/wake_ping_2.wav", "Assets/Sounds/wake_ping_3.wav", "Assets/Sounds/wake_ping_4.wav", "Assets/Sounds/wake_ping_5.wav"],
        [SoundEffect.CmdOk] = ["Assets/Sounds/cmd_ok.wav", "Assets/Sounds/cmd_ok_2.wav", "Assets/Sounds/cmd_ok_3.wav", "Assets/Sounds/cmd_ok_4.wav"],
        [SoundEffect.CmdError] = ["Assets/Sounds/cmd_error.wav", "Assets/Sounds/cmd_error_2.wav", "Assets/Sounds/cmd_error_3.wav", "Assets/Sounds/cmd_error_4.wav"],
        [SoundEffect.GlitchBurst] = ["Assets/Sounds/glitch_burst.wav", "Assets/Sounds/glitch_burst_2.wav", "Assets/Sounds/glitch_burst_3.wav", "Assets/Sounds/glitch_burst_4.wav"],
        [SoundEffect.BubbleBlip] = ["Assets/Sounds/bubble_blip.wav", "Assets/Sounds/bubble_blip_2.wav", "Assets/Sounds/bubble_blip_3.wav", "Assets/Sounds/bubble_blip_4.wav", "Assets/Sounds/bubble_blip_5.wav"],
        [SoundEffect.UiOpen] = ["Assets/Sounds/ui_open.wav", "Assets/Sounds/ui_open_2.wav", "Assets/Sounds/ui_open_3.wav", "Assets/Sounds/ui_open_4.wav"],
        [SoundEffect.UiClose] = ["Assets/Sounds/ui_close.wav", "Assets/Sounds/ui_close_2.wav", "Assets/Sounds/ui_close_3.wav", "Assets/Sounds/ui_close_4.wav"],
        [SoundEffect.UiClick] = ["Assets/Sounds/ui_click.wav", "Assets/Sounds/ui_click_2.wav", "Assets/Sounds/ui_click_3.wav", "Assets/Sounds/ui_click_4.wav", "Assets/Sounds/ui_click_5.wav"],
        [SoundEffect.UiTick] = ["Assets/Sounds/ui_tick.wav", "Assets/Sounds/ui_tick_2.wav", "Assets/Sounds/ui_tick_3.wav", "Assets/Sounds/ui_tick_4.wav"],
        [SoundEffect.StartupBoot] = ["Assets/Sounds/startup_boot.wav", "Assets/Sounds/startup_boot_2.wav", "Assets/Sounds/startup_boot_3.wav"],
        [SoundEffect.ShutdownPowerOff] = ["Assets/Sounds/shutdown_poweroff.wav", "Assets/Sounds/shutdown_poweroff_2.wav", "Assets/Sounds/shutdown_poweroff_3.wav"],
        [SoundEffect.TabSwitch] = ["Assets/Sounds/tab_switch.wav", "Assets/Sounds/tab_switch_2.wav", "Assets/Sounds/tab_switch_3.wav", "Assets/Sounds/tab_switch_4.wav"]
    }.ToFrozenDictionary();

    private readonly Dictionary<SoundEffect, List<float[]>> _cachedSounds = new();
    private readonly Dictionary<SoundEffect, int> _lastVariantIndex = new();
    private readonly Lock _variantLock = new();
    private readonly Lock _outputLock = new();
    private readonly WaveFormat _mixerFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);
    private readonly MixingSampleProvider _mixer;
    private readonly Func<IWavePlayer> _outputFactory;
    private MMDeviceEnumerator? _deviceEnumerator;
    private MMDeviceNotificationClient? _deviceNotifications;
    private IWavePlayer? _outputDevice;
    private int _outputRestartPending;
    private int _disposed;

    public bool IsEnabled { get; set; } = true;
    public double Volume { get; set; } = 0.3;

    public static IReadOnlyDictionary<SoundEffect, string[]> BuiltInResourcePaths => ResourcePaths;

    public SoundService(Func<string, Stream?>? resourceStreamProvider = null)
        : this(resourceStreamProvider, () => new WaveOut(), observeDeviceChanges: true)
    {
    }

    internal SoundService(
        Func<string, Stream?>? resourceStreamProvider,
        Func<IWavePlayer> outputFactory,
        bool observeDeviceChanges)
    {
        _outputFactory = outputFactory;
        _mixer = new MixingSampleProvider(_mixerFormat) { ReadFully = true };
        EnsureOutputDevice();

        if (observeDeviceChanges)
        {
            TrySubscribeToDeviceNotifications();
        }

        if (resourceStreamProvider != null)
        {
            PreloadSounds(resourceStreamProvider);
        }
    }

    private void PreloadSounds(Func<string, Stream?> resourceStreamProvider)
    {
        foreach (var (effect, relativePaths) in ResourcePaths)
        {
            var variants = new List<float[]>(relativePaths.Length);
            foreach (string relativePath in relativePaths)
            {
                float[]? samples = TryLoadResourceSamples(resourceStreamProvider, relativePath);
                if (samples is { Length: > 0 }) variants.Add(samples);
            }

            if (variants.Count > 0) _cachedSounds[effect] = variants;
        }
    }

    private float[]? TryLoadResourceSamples(Func<string, Stream?> resourceStreamProvider, string relativePath)
    {
        try
        {
            using var stream = resourceStreamProvider(relativePath);
            if (stream == null) return null;
            using var reader = new WaveFileReader(stream);
            return ReadAndNormalizeSamples(reader.ToSampleProvider());
        }
        catch
        {
            return null;
        }
    }

    private float[] ReadAndNormalizeSamples(ISampleProvider sampleProvider)
    {
        if (sampleProvider.WaveFormat.Channels > 1)
        {
            sampleProvider = sampleProvider.ToMono();
        }
        if (sampleProvider.WaveFormat.SampleRate != _mixerFormat.SampleRate)
        {
            sampleProvider = new WdlResamplingSampleProvider(sampleProvider, _mixerFormat.SampleRate);
        }

        float[] buffer = ArrayPool<float>.Shared.Rent(4096);
        try
        {
            var allSamples = new List<float>(_mixerFormat.SampleRate);
            int read;
            while ((read = sampleProvider.Read(buffer.AsSpan())) > 0)
            {
                allSamples.AddRange(buffer.AsSpan(0, read));
            }

            float[] samples = allSamples.ToArray();
            NormalizeSamples(samples);
            return samples;
        }
        finally
        {
            ArrayPool<float>.Shared.Return(buffer);
        }
    }

    public void Play(SoundEffect effect)
    {
        if (Volatile.Read(ref _disposed) == 1 || !IsEnabled || Volume <= 0.001) return;
        if (!_cachedSounds.TryGetValue(effect, out var variants) || variants.Count == 0) return;

        int idx;
        lock (_variantLock)
        {
            int lastIndex = _lastVariantIndex.GetValueOrDefault(effect, -1);
            idx = PickVariantIndex(variants.Count, lastIndex);
            _lastVariantIndex[effect] = idx;
        }
        float[] samples = variants[idx];
        if (!EnsureOutputDevice()) return;
        float vol = MapPerceptualVolume(Volume);
        _mixer.AddMixerInput(new CachedSoundSampleProvider(samples, _mixerFormat, vol));
    }

    public static int PickVariantIndex(int variantCount, Random? rand = null) =>
        variantCount <= 1 ? 0 : (rand ?? Random.Shared).Next(variantCount);

    public static int PickVariantIndex(int variantCount, int lastIndex, Random? rand = null)
    {
        if (variantCount <= 1) return 0;
        if (lastIndex < 0 || lastIndex >= variantCount) return PickVariantIndex(variantCount, rand);

        int pick = (rand ?? Random.Shared).Next(variantCount - 1);
        return pick >= lastIndex ? pick + 1 : pick;
    }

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

    // WaveOut привязан к устройству вывода на момент открытия: при выключении наушников
    // старый поток молча умирает, и без пересоздания звук не возвращается до перезапуска.
    // Уведомления о смене устройства только выставляют флаг — само пересоздание происходит
    // здесь, на потоке Play, а не в колбэке audio worker thread (ему нельзя блокироваться).
    private bool EnsureOutputDevice()
    {
        lock (_outputLock)
        {
            if (Volatile.Read(ref _disposed) == 1) return false;

            bool needsRestart;
            try
            {
                needsRestart = Volatile.Read(ref _outputRestartPending) == 1
                    || _outputDevice == null
                    || _outputDevice.PlaybackState != PlaybackState.Playing;
            }
            catch
            {
                needsRestart = true;
            }

            if (!needsRestart) return true;

            DisposeOutputDeviceLocked();

            IWavePlayer? created = null;
            try
            {
                created = _outputFactory();
                created.PlaybackStopped += OnOutputPlaybackStopped;
                created.Init(_mixer);
                created.Play();
                _outputDevice = created;
                Volatile.Write(ref _outputRestartPending, 0);
                return true;
            }
            catch
            {
                // Устройства нет или оно ещё не поднялось после переподключения: миксер и кэш
                // сохраняем, следующая Play повторит попытку уже на актуальном устройстве.
                if (created != null)
                {
                    created.PlaybackStopped -= OnOutputPlaybackStopped;
                    try { created.Dispose(); } catch { }
                }
                _outputDevice = null;
                Volatile.Write(ref _outputRestartPending, 1);
                return false;
            }
        }
    }

    private void DisposeOutputDeviceLocked()
    {
        var old = _outputDevice;
        _outputDevice = null;
        if (old == null) return;
        old.PlaybackStopped -= OnOutputPlaybackStopped;
        try { old.Stop(); } catch { }
        try { old.Dispose(); } catch { }
    }

    private void OnOutputPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        // Поток умер сам (устройство исчезло посреди воспроизведения) — пересоздадим на следующем Play.
        if (Volatile.Read(ref _disposed) == 1) return;
        if (!ReferenceEquals(sender, Volatile.Read(ref _outputDevice))) return;
        Volatile.Write(ref _outputRestartPending, 1);
    }

    internal void RequestOutputRestart() => Volatile.Write(ref _outputRestartPending, 1);

    private void TrySubscribeToDeviceNotifications()
    {
        try
        {
            _deviceEnumerator = new MMDeviceEnumerator();
            _deviceNotifications = _deviceEnumerator.CreateNotificationClient(useSynchronizationContext: false);
            _deviceNotifications.DefaultDeviceChanged += OnDefaultDeviceChanged;
            _deviceNotifications.DeviceStateChanged += OnDeviceStateChanged;
            _deviceNotifications.DeviceRemoved += OnDeviceRemoved;
        }
        catch
        {
            // Уведомления — best effort: остановка потока по-прежнему ловится через
            // PlaybackState/PlaybackStopped в EnsureOutputDevice.
            try { _deviceNotifications?.Dispose(); } catch { }
            try { _deviceEnumerator?.Dispose(); } catch { }
            _deviceNotifications = null;
            _deviceEnumerator = null;
        }
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
    {
        if (e.Flow == DataFlow.Render) RequestOutputRestart();
    }

    private void OnDeviceStateChanged(object? sender, DeviceStateChangedEventArgs e) => RequestOutputRestart();

    private void OnDeviceRemoved(object? sender, DeviceNotificationEventArgs e) => RequestOutputRestart();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        Volatile.Write(ref _outputRestartPending, 0);

        if (_deviceNotifications != null)
        {
            _deviceNotifications.DefaultDeviceChanged -= OnDefaultDeviceChanged;
            _deviceNotifications.DeviceStateChanged -= OnDeviceStateChanged;
            _deviceNotifications.DeviceRemoved -= OnDeviceRemoved;
            try { _deviceNotifications.Dispose(); } catch { }
        }
        try { _deviceEnumerator?.Dispose(); } catch { }

        lock (_outputLock)
        {
            DisposeOutputDeviceLocked();
        }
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
