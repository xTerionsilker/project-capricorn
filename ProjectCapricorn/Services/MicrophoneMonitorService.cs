using System;
using System.Buffers;
using NAudio.Wave;

namespace ProjectCapricorn.Services;

/// <summary>
/// Сервис прослушивания собственного микрофона для проверки громкости и чувствительности в настройках.
/// </summary>
public interface IMicrophoneMonitorService : IDisposable
{
    bool IsRunning { get; }
    float Gain { get; set; }
    event Action<float>? LevelChanged;
    bool TryStart(int deviceNumber, float gain, out string? errorMessage);
    void Stop();
}

public sealed class MicrophoneMonitorService : IMicrophoneMonitorService
{
    private readonly Lock _sync = new();
    private WaveIn? _waveIn;
    private WaveOut? _waveOut;
    private BufferedWaveProvider? _bufferProvider;
    private float _gain = 1.0f;
    private bool _isRunning;
    private int _disposed;

    public bool IsRunning
    {
        get { lock (_sync) return _isRunning; }
    }

    public float Gain
    {
        get => Volatile.Read(ref _gain);
        set => Volatile.Write(ref _gain, SpeechAudioPipeline.ClampMicrophoneGain(value));
    }

    public event Action<float>? LevelChanged;

    public bool TryStart(int deviceNumber, float gain, out string? errorMessage)
    {
        errorMessage = null;
        if (Volatile.Read(ref _disposed) == 1)
        {
            errorMessage = "Монитор микрофона уже освобождён.";
            return false;
        }

        if (WaveIn.DeviceCount <= 0)
        {
            errorMessage = "Микрофоны не обнаружены.";
            return false;
        }

        lock (_sync)
        {
            StopInternal();
            Gain = gain;

            try
            {
                int deviceIndex = deviceNumber >= 0 && deviceNumber < WaveIn.DeviceCount ? deviceNumber : 0;
                var format = new WaveFormat(SpeechAudioPipeline.DefaultSampleRate, 16, 1);
                var bufferProvider = new BufferedWaveProvider(format)
                {
                    DiscardOnBufferOverflow = true
                };

                var waveOut = new WaveOut();
                waveOut.Init(bufferProvider);
                waveOut.Play();

                var waveIn = new WaveIn
                {
                    DeviceNumber = deviceIndex,
                    WaveFormat = format,
                    BufferMilliseconds = 30
                };
                waveIn.DataAvailable += OnDataAvailable;
                waveIn.StartRecording();

                _bufferProvider = bufferProvider;
                _waveOut = waveOut;
                _waveIn = waveIn;
                _isRunning = true;
                return true;
            }
            catch (Exception ex)
            {
                StopInternal();
                errorMessage = ex.Message;
                return false;
            }
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _disposed) == 1 || e.BytesRecorded < 2) return;

        BufferedWaveProvider? target;
        lock (_sync)
        {
            if (!_isRunning || _bufferProvider is null) return;
            target = _bufferProvider;
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(e.BytesRecorded);
        try
        {
            Buffer.BlockCopy(e.Buffer, 0, rented, 0, e.BytesRecorded);
            SpeechAudioPipeline.ApplyPcm16Gain(rented, e.BytesRecorded, Volatile.Read(ref _gain));
            if (target.BufferedDuration.TotalMilliseconds > 250)
            {
                target.ClearBuffer();
            }
            target.AddSamples(rented, 0, e.BytesRecorded);
            float peak = SpeechAudioPipeline.CalculatePcm16PeakLevel(rented, e.BytesRecorded);
            LevelChanged?.Invoke(peak);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            StopInternal();
        }
        LevelChanged?.Invoke(0f);
    }

    private void StopInternal()
    {
        _isRunning = false;
        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            try { _waveIn.StopRecording(); } catch { }
            try { _waveIn.Dispose(); } catch { }
            _waveIn = null;
        }
        if (_waveOut is not null)
        {
            try { _waveOut.Stop(); } catch { }
            try { _waveOut.Dispose(); } catch { }
            _waveOut = null;
        }
        _bufferProvider = null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        Stop();
    }
}