using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using NAudio.Wave;
using ProjectCapricorn.Constants;
using SherpaOnnx;

namespace ProjectCapricorn.Services;

public sealed class GigaAmSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelUrl =
        "https://huggingface.co/Altushkins/GigaAM-v4-onnx/resolve/main/gigaam-v4-ru-en/model.int8.onnx";
    private const string TokensUrl =
        "https://huggingface.co/Altushkins/GigaAM-v4-onnx/resolve/main/gigaam-v4-ru-en/tokens.txt";
    private const string ModelFolderName = "gigaam-v4-ru-en-ctc-int8";
    private const string ModelFileName = "model.int8.onnx";
    private const string TokensFileName = "tokens.txt";

    private const int SampleRate = 16000;
    private const float SpeechRmsThreshold = 0.015f;
    private const int SilenceFlushMs = 550;
    private const int MinSpeechSamples = SampleRate / 3;
    private const int MaxSpeechSamples = SampleRate * 6;

    private OfflineRecognizer? _recognizer;
    private WaveIn? _waveIn;
    private Channel<float[]>? _segmentChannel;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;

    private readonly List<float> _speechBuffer = new(SampleRate * 2);
    private float[] _chunkBuffer = [];
    private readonly int _deviceNumber;
    private readonly Lock _nativeLock = new();
    private bool _isSpeaking;
    private int _silenceMs;
    private int _isDisposed;

    public GigaAmSpeechRecognitionService(int deviceNumber = 0)
    {
        _deviceNumber = deviceNumber;
    }

    public event Action<string>? SpeechRecognized;
    public event Action<string, string>? StatusReported;

    public static string GetModelDirectory() =>
        Path.Combine(ModelDownloadHelper.GetModelsRoot(), "gigaam", ModelFolderName);

    public async Task InitializeAndStartAsync(CancellationToken ct = default)
    {
        string modelDir = GetModelDirectory();
        string modelPath = Path.Combine(modelDir, ModelFileName);
        string tokensPath = Path.Combine(modelDir, TokensFileName);

        if (!HasRequiredModelFiles(modelDir))
        {
            StatusReported?.Invoke(CapriPhrases.GigaAmDownloading, "DOWNLOAD");
            try
            {
                await ModelDownloadHelper.DownloadFileAsync(TokensUrl, tokensPath, ct);
                await ModelDownloadHelper.DownloadFileAsync(ModelUrl, modelPath, ct);
            }
            catch (Exception ex)
            {
                StatusReported?.Invoke(CapriPhrases.GigaAmDownloadFailed(ex.Message), "ERROR");
                return;
            }
        }

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        if (!HasRequiredModelFiles(modelDir))
        {
            StatusReported?.Invoke(CapriPhrases.GigaAmModelMissing, "ERROR");
            return;
        }

        StatusReported?.Invoke(CapriPhrases.GigaAmInitializing, "INIT");
        await Task.Run(() =>
        {
            var config = new OfflineRecognizerConfig();
            config.FeatConfig.SampleRate = SampleRate;
            config.FeatConfig.FeatureDim = 64;
            config.ModelConfig.NeMoCtc.Model = modelPath;
            config.ModelConfig.Tokens = tokensPath;
            config.ModelConfig.ModelType = "nemo_ctc";
            config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 4, 1, 2);
            config.ModelConfig.Provider = "cpu";
            config.DecodingMethod = "greedy_search";

            var recognizer = new OfflineRecognizer(config);

            lock (_nativeLock)
            {
                if (Volatile.Read(ref _isDisposed) == 1)
                {
                    recognizer.Dispose();
                    return;
                }
                _recognizer = recognizer;
            }
        }, ct);

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke(CapriPhrases.NoMicrophone, "WARN");
            return;
        }

        _segmentChannel = Channel.CreateBounded<float[]>(
            new BoundedChannelOptions(4)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true
            });
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Run(() => ProcessSegmentsLoopAsync(_workerCts.Token), _workerCts.Token);

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn { DeviceNumber = deviceIndex, WaveFormat = new WaveFormat(SampleRate, 16, 1) };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.GigaAmReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _isDisposed) == 1 || _segmentChannel == null || e.BytesRecorded < 2) return;

        int sampleCount = e.BytesRecorded / 2;
        if (_chunkBuffer.Length < sampleCount) _chunkBuffer = new float[sampleCount];
        ReadOnlySpan<short> pcm = MemoryMarshal.Cast<byte, short>(e.Buffer.AsSpan(0, sampleCount * 2));
        double sumSq = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            float normalized = pcm[i] / 32768f;
            _chunkBuffer[i] = normalized;
            sumSq += normalized * normalized;
        }

        float rms = (float)Math.Sqrt(sumSq / sampleCount);
        int chunkMs = (sampleCount * 1000) / SampleRate;

        if (rms >= SpeechRmsThreshold)
        {
            _isSpeaking = true;
            _silenceMs = 0;
            _speechBuffer.AddRange(_chunkBuffer.AsSpan(0, sampleCount));
        }
        else if (_isSpeaking)
        {
            _silenceMs += chunkMs;
            _speechBuffer.AddRange(_chunkBuffer.AsSpan(0, sampleCount));
            if (_silenceMs >= SilenceFlushMs)
            {
                FlushSpeechBuffer();
                return;
            }
        }

        if (_speechBuffer.Count >= MaxSpeechSamples)
        {
            FlushSpeechBuffer();
        }
    }

    private void FlushSpeechBuffer()
    {
        _isSpeaking = false;
        _silenceMs = 0;

        if (_speechBuffer.Count >= MinSpeechSamples && _segmentChannel != null)
        {
            var segment = _speechBuffer.ToArray();
            _segmentChannel.Writer.TryWrite(segment);
        }

        _speechBuffer.Clear();
    }

    private async Task ProcessSegmentsLoopAsync(CancellationToken ct)
    {
        if (_segmentChannel == null || _recognizer == null) return;

        try
        {
            await foreach (var segment in _segmentChannel.Reader.ReadAllAsync(ct))
            {
                if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) break;
                try
                {
                    using var stream = _recognizer.CreateStream();
                    stream.AcceptWaveform(SampleRate, segment);
                    _recognizer.Decode(stream);

                    string text = stream.Result.Text?.Trim() ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        SpeechRecognized?.Invoke(text);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    StatusReported?.Invoke(CapriPhrases.GigaAmError(ex.Message), "ERROR");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public static bool HasRequiredModelFiles(string modelDir)
    {
        return Directory.Exists(modelDir)
            && File.Exists(Path.Combine(modelDir, ModelFileName))
            && File.Exists(Path.Combine(modelDir, TokensFileName));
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

        _segmentChannel?.Writer.TryComplete();
        _workerCts?.Cancel();
        bool workerDone = _workerTask == null || _workerTask.IsCompleted;
        if (!workerDone)
        {
            try { workerDone = _workerTask!.Wait(1500); } catch { workerDone = true; }
        }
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
            _recognizer?.Dispose();
            _recognizer = null;
        }
    }
}