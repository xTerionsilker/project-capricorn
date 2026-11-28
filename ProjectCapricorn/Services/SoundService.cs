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
    UiTick
}

public sealed class SoundService : IDisposable
{
    private static readonly Dictionary<SoundEffect, string> ResourcePaths = new()
    {
        [SoundEffect.ArriveLightning] = "Assets/Sounds/arrive_lightning.wav",
        [SoundEffect.DepartLightning] = "Assets/Sounds/depart_lightning.wav",
        [SoundEffect.WakePing] = "Assets/Sounds/wake_ping.wav",
        [SoundEffect.CmdOk] = "Assets/Sounds/cmd_ok.wav",
        [SoundEffect.CmdError] = "Assets/Sounds/cmd_error.wav",
        [SoundEffect.GlitchBurst] = "Assets/Sounds/glitch_burst.wav",
        [SoundEffect.BubbleBlip] = "Assets/Sounds/bubble_blip.wav",
        [SoundEffect.UiOpen] = "Assets/Sounds/ui_open.wav",
        [SoundEffect.UiClose] = "Assets/Sounds/ui_close.wav",
        [SoundEffect.UiClick] = "Assets/Sounds/ui_click.wav",
        [SoundEffect.UiTick] = "Assets/Sounds/ui_tick.wav"
    };

    private readonly Dictionary<SoundEffect, float[]> _cachedSounds = new();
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
        foreach (var (effect, relativePath) in ResourcePaths)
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

            _cachedSounds[effect] = allSamples.ToArray();
        }
    }

    public void Play(SoundEffect effect)
    {
        if (_disposed || !IsEnabled || Volume <= 0.001 || _mixer == null) return;
        if (!_cachedSounds.TryGetValue(effect, out float[]? samples) || samples.Length == 0) return;

        float vol = (float)Math.Clamp(Volume, 0.0, 1.0);
        _mixer.AddMixerInput(new CachedSoundSampleProvider(samples, _mixerFormat, vol));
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
