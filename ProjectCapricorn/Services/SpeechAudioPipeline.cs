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

    public void ProcessPcm16(byte[] pcmBytes, int byteCount, ChannelWriter<(float[] Buffer, int Length)> writer)
    {
        if (byteCount < 2) return;

        int sampleCount = byteCount / 2;
        if (_chunkBuffer.Length < sampleCount) _chunkBuffer = new float[sampleCount];

        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(pcmBytes.AsSpan(0, sampleCount * 2));
        double sumSq = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float normalized = pcm[i] / 32768f;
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
