using System.Buffers;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using NAudio.Wave;
using ProjectCapricorn.Constants;
using SherpaOnnx;

namespace ProjectCapricorn.Services;

public sealed class SherpaSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelDownloadUrl =
        "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-streaming-zipformer-small-ru-vosk-int8-2025-08-16.tar.bz2";
    private const string ModelFolderName = "sherpa-onnx-streaming-zipformer-small-ru-vosk-int8-2025-08-16";

    private OnlineRecognizer? _recognizer;
    private OnlineStream? _stream;
    private WaveIn? _waveIn;
    private Channel<(byte[] Buffer, int Length)>? _audioChannel;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;
    private float[] _sampleBuffer = [];
    private readonly int _deviceNumber;
    private readonly Lock _nativeLock = new();
    private float _microphoneGain;
    private int _isDisposed;

    public SherpaSpeechRecognitionService(int deviceNumber = 0, float microphoneGain = 1.0f)
    {
        _deviceNumber = deviceNumber;
        _microphoneGain = SpeechAudioPipeline.ClampMicrophoneGain(microphoneGain);
    }

    public float MicrophoneGain
    {
        get => Volatile.Read(ref _microphoneGain);
        set => Volatile.Write(ref _microphoneGain, SpeechAudioPipeline.ClampMicrophoneGain(value));
    }

    public event Action<string>? SpeechRecognized;
    public event Action<string, string>? StatusReported;

    public static string GetModelDirectory() =>
        Path.Combine(ModelDownloadHelper.GetModelsRoot(), "sherpa", ModelFolderName);

    public async Task InitializeAndStartAsync(CancellationToken ct = default)
    {
        string modelDir = GetModelDirectory();
        if (!HasRequiredModelFiles(modelDir))
        {
            if (Directory.Exists(modelDir))
            {
                Directory.Delete(modelDir, recursive: true);
            }

            StatusReported?.Invoke(CapriPhrases.SherpaDownloading, "DOWNLOAD");
            try
            {
                await ModelDownloadHelper.DownloadAndExtractTarBz2Async(
                    ModelDownloadUrl,
                    Path.GetDirectoryName(modelDir)!,
                    ct);
            }
            catch (Exception ex)
            {
                if (Directory.Exists(modelDir) && !HasRequiredModelFiles(modelDir))
                {
                    Directory.Delete(modelDir, recursive: true);
                }

                StatusReported?.Invoke(CapriPhrases.SherpaDownloadFailed(ex.Message), "ERROR");
                return;
            }
        }

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        string? encoder = FindOnnxFile(modelDir, "encoder");
        string? decoder = FindOnnxFile(modelDir, "decoder");
        string? joiner = FindOnnxFile(modelDir, "joiner");
        string tokens = Path.Combine(modelDir, "tokens.txt");

        if (encoder == null || decoder == null || joiner == null || !File.Exists(tokens))
        {
            StatusReported?.Invoke(CapriPhrases.SherpaModelMissing, "ERROR");
            return;
        }

        StatusReported?.Invoke(CapriPhrases.SherpaInitializing, "INIT");
        await Task.Run(() =>
        {
            var config = new OnlineRecognizerConfig();
            config.FeatConfig.SampleRate = 16000;
            config.FeatConfig.FeatureDim = 80;
            config.ModelConfig.Transducer.Encoder = encoder;
            config.ModelConfig.Transducer.Decoder = decoder;
            config.ModelConfig.Transducer.Joiner = joiner;
            config.ModelConfig.Tokens = tokens;
            config.ModelConfig.ModelType = "zipformer2";
            config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 4, 1, 2);
            config.ModelConfig.Provider = "cpu";
            config.DecodingMethod = "greedy_search";
            config.EnableEndpoint = 1;
            config.Rule1MinTrailingSilence = 2.4f;
            config.Rule2MinTrailingSilence = 0.8f;
            config.Rule3MinUtteranceLength = 20.0f;

            var recognizer = new OnlineRecognizer(config);
            var stream = recognizer.CreateStream();

            lock (_nativeLock)
            {
                if (Volatile.Read(ref _isDisposed) == 1)
                {
                    stream.Dispose();
                    recognizer.Dispose();
                    return;
                }
                _recognizer = recognizer;
                _stream = stream;
            }
        }, ct);

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke(CapriPhrases.NoMicrophone, "WARN");
            return;
        }

        _audioChannel = SpeechAudioPipeline.CreatePooledChannel<byte>(16);
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Run(() => ProcessAudioLoopAsync(_workerCts.Token), _workerCts.Token);

        _waveIn = SpeechAudioPipeline.CreateWaveIn(_deviceNumber);
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.SherpaReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _isDisposed) == 1 || _audioChannel == null || e.BytesRecorded < 2) return;

        byte[] rented = ArrayPool<byte>.Shared.Rent(e.BytesRecorded);
        Buffer.BlockCopy(e.Buffer, 0, rented, 0, e.BytesRecorded);
        if (!_audioChannel.Writer.TryWrite((rented, e.BytesRecorded)))
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private async Task ProcessAudioLoopAsync(CancellationToken ct)
    {
        if (_audioChannel == null || _recognizer == null || _stream == null) return;

        // RMS-гейт как у GigaAM: пока реплики нет, тишину в стриминговый распознаватель
        // не кормим — иначе zipformer непрерывно декодирует пустой звук. Последний тихий
        // чанк держим как pre-roll, чтобы не срезать начало первого слова; как только
        // реплика началась, кормим всё подряд (включая тишину) до endpoint по правилам модели.
        bool utteranceActive = false;
        float[]? preRollBuffer = null;
        bool hasPreRoll = false;

        try
        {
            await foreach (var (buffer, length) in _audioChannel.Reader.ReadAllAsync(ct))
            {
                try
                {
                    if (Volatile.Read(ref _isDisposed) == 1) break;

                    int sampleCount = length / 2;
                    if (_sampleBuffer.Length != sampleCount) _sampleBuffer = new float[sampleCount];

                    float gain = Volatile.Read(ref _microphoneGain);
                    ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(0, sampleCount * 2));
                    double sumSq = 0;
                    for (int i = 0; i < sampleCount; i++)
                    {
                        float normalized = Math.Clamp((pcm[i] / 32768f) * gain, -1.0f, 1.0f);
                        _sampleBuffer[i] = normalized;
                        sumSq += normalized * normalized;
                    }

                    float rms = sampleCount > 0 ? (float)Math.Sqrt(sumSq / sampleCount) : 0f;

                    if (!utteranceActive && !SpeechAudioPipeline.IsSpeechLevel(rms))
                    {
                        if (preRollBuffer == null || preRollBuffer.Length != sampleCount)
                        {
                            preRollBuffer = new float[sampleCount];
                        }
                        Array.Copy(_sampleBuffer, preRollBuffer, sampleCount);
                        hasPreRoll = true;
                        continue;
                    }

                    if (!utteranceActive)
                    {
                        utteranceActive = true;
                        if (hasPreRoll && preRollBuffer != null)
                        {
                            _stream.AcceptWaveform(16000, preRollBuffer);
                            while (_recognizer.IsReady(_stream))
                            {
                                _recognizer.Decode(_stream);
                            }
                        }
                        hasPreRoll = false;
                    }

                    _stream.AcceptWaveform(16000, _sampleBuffer);
                    while (_recognizer.IsReady(_stream))
                    {
                        _recognizer.Decode(_stream);
                    }

                    if (_recognizer.IsEndpoint(_stream))
                    {
                        string text = _recognizer.GetResult(_stream).Text?.Trim() ?? string.Empty;
                        _recognizer.Reset(_stream);
                        utteranceActive = false;
                        hasPreRoll = false;
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            SpeechRecognized?.Invoke(text);
                        }
                    }
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(buffer);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static bool HasRequiredModelFiles(string dir) =>
        Directory.Exists(dir)
        && FindOnnxFile(dir, "encoder") != null
        && FindOnnxFile(dir, "decoder") != null
        && FindOnnxFile(dir, "joiner") != null
        && File.Exists(Path.Combine(dir, "tokens.txt"));

    private static string? FindOnnxFile(string dir, string prefix)
    {
        var files = Directory.GetFiles(dir, $"{prefix}*.onnx");
        return Array.Find(files, f => f.EndsWith(".int8.onnx", StringComparison.OrdinalIgnoreCase))
            ?? (files.Length > 0 ? files[0] : null);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 1) return;

        if (_waveIn != null)
        {
            _waveIn.DataAvailable -= OnAudioDataAvailable;
            _waveIn.StopRecording();
            _waveIn.Dispose();
            _waveIn = null;
        }

        _audioChannel?.Writer.TryComplete();
        _workerCts?.Cancel();
        bool workerDone = _workerTask == null || _workerTask.IsCompleted;
        if (!workerDone)
        {
            try { workerDone = _workerTask!.Wait(1500); } catch { workerDone = true; }
        }
        SpeechAudioPipeline.DrainPooledChannel(_audioChannel);
        _workerCts?.Dispose();
        if (workerDone)
        {
            DisposeNativeResources();
        }
        else
        {
            _ = _workerTask!.ContinueWith(_ => DisposeNativeResources(), TaskScheduler.Default);
        }
    }

    private void DisposeNativeResources()
    {
        lock (_nativeLock)
        {
            _stream?.Dispose();
            _recognizer?.Dispose();
            _stream = null;
            _recognizer = null;
        }
    }
}
