using System.Buffers;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using NAudio.Wave;

namespace ProjectCapricorn.Services;

/// <summary>
/// Утилиты аудиопотока для STT-движков (захват WaveIn и пулированные каналы).
/// </summary>
internal static class SpeechAudioPipeline
{
    public const int DefaultSampleRate = 16000;
    public const float MinMicrophoneGain = 0.1f;
    public const float MaxMicrophoneGain = 3.0f;

    public static float ClampMicrophoneGain(double gain) =>
        double.IsNaN(gain) || double.IsInfinity(gain)
            ? 1.0f
            : (float)Math.Clamp(gain, MinMicrophoneGain, MaxMicrophoneGain);

    public static void ApplyPcm16Gain(byte[] pcmBytes, int byteCount, float gain)
    {
        if (byteCount < 2 || MathF.Abs(gain - 1.0f) < 0.001f) return;

        int sampleCount = Math.Min(byteCount / 2, pcmBytes.Length / 2);
        Span<short> pcm = MemoryMarshal.Cast<byte, short>(pcmBytes.AsSpan(0, sampleCount * 2));
        for (int i = 0; i < sampleCount; i++)
        {
            float scaled = pcm[i] * gain;
            pcm[i] = (short)Math.Clamp((int)MathF.Round(scaled), short.MinValue, short.MaxValue);
        }
    }

    public static float CalculatePcm16PeakLevel(byte[] pcmBytes, int byteCount)
    {
        if (byteCount < 2) return 0f;

        int sampleCount = Math.Min(byteCount / 2, pcmBytes.Length / 2);
        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(pcmBytes.AsSpan(0, sampleCount * 2));
        int maxAbs = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            int sample = pcm[i];
            int abs = sample == short.MinValue ? 32768 : Math.Abs(sample);
            if (abs > maxAbs) maxAbs = abs;
        }

        return Math.Clamp(maxAbs / 32768f, 0f, 1f);
    }

    public static WaveIn CreateWaveIn(int deviceNumber, int sampleRate = DefaultSampleRate)
    {
        int deviceIndex = deviceNumber >= 0 && deviceNumber < WaveIn.DeviceCount ? deviceNumber : 0;
        return new WaveIn
        {
            DeviceNumber = deviceIndex,
            WaveFormat = new WaveFormat(sampleRate, 16, 1)
        };
    }

    public static Channel<(TBuffer[] Buffer, int Length)> CreatePooledChannel<TBuffer>(int capacity) =>
        Channel.CreateBounded<(TBuffer[] Buffer, int Length)>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true
            },
            dropped => ArrayPool<TBuffer>.Shared.Return(dropped.Buffer));

    public static void DrainPooledChannel<TBuffer>(Channel<(TBuffer[] Buffer, int Length)>? channel)
    {
        if (channel == null) return;
        while (channel.Reader.TryRead(out var leftover))
        {
            ArrayPool<TBuffer>.Shared.Return(leftover.Buffer);
        }
    }
}

/// <summary>
/// Накапливает PCM16-чанки, выделяет речевые сегменты по RMS VAD и отдаёт их через ArrayPool&lt;float&gt;.
/// </summary>
internal sealed class VoiceActivitySegmentBuffer(
    int sampleRate = SpeechAudioPipeline.DefaultSampleRate,
    float rmsThreshold = 0.015f,
    int silenceFlushMs = 550,
    int minSpeechSamples = SpeechAudioPipeline.DefaultSampleRate / 3,
    int maxSpeechSamples = SpeechAudioPipeline.DefaultSampleRate * 6)
{
    private readonly List<float> _speechBuffer = new(sampleRate * 2);
    private float[] _chunkBuffer = [];
    private bool _isSpeaking;
    private int _silenceMs;

    public void ProcessPcm16(
        byte[] pcmBytes,
        int byteCount,
        ChannelWriter<(float[] Buffer, int Length)> writer,
        float gain = 1.0f)
    {
        if (byteCount < 2) return;

        int sampleCount = byteCount / 2;
        if (_chunkBuffer.Length < sampleCount) _chunkBuffer = new float[sampleCount];

        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(pcmBytes.AsSpan(0, sampleCount * 2));
        double sumSq = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float normalized = Math.Clamp((pcm[i] / 32768f) * gain, -1.0f, 1.0f);
            _chunkBuffer[i] = normalized;
            sumSq += normalized * normalized;
        }

        float rms = (float)Math.Sqrt(sumSq / sampleCount);
        int chunkMs = (sampleCount * 1000) / sampleRate;

        if (rms >= rmsThreshold)
        {
            _isSpeaking = true;
            _silenceMs = 0;
            _speechBuffer.AddRange(_chunkBuffer.AsSpan(0, sampleCount));
        }
        else if (_isSpeaking)
        {
            _silenceMs += chunkMs;
            _speechBuffer.AddRange(_chunkBuffer.AsSpan(0, sampleCount));
            if (_silenceMs >= silenceFlushMs)
            {
                Flush(writer);
                return;
            }
        }

        if (_speechBuffer.Count >= maxSpeechSamples)
        {
            Flush(writer);
        }
    }

    public void Flush(ChannelWriter<(float[] Buffer, int Length)> writer)
    {
        _isSpeaking = false;
        _silenceMs = 0;

        if (_speechBuffer.Count >= minSpeechSamples)
        {
            int length = _speechBuffer.Count;
            float[] rented = ArrayPool<float>.Shared.Rent(length);
            _speechBuffer.CopyTo(rented, 0);
            if (!writer.TryWrite((rented, length)))
            {
                ArrayPool<float>.Shared.Return(rented);
            }
        }

        _speechBuffer.Clear();
    }
}
