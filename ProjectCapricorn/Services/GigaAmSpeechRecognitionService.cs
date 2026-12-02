using System.Collections.Concurrent;
using System.IO;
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
    private BlockingCollection<float[]>? _segmentQueue;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;

    private readonly List<float> _speechBuffer = [];
    private float[] _chunkBuffer = [];
    private readonly int _deviceNumber;
    private bool _isSpeaking;
    private int _silenceMs;
    private bool _isDisposed;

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

        if (ct.IsCancellationRequested || _isDisposed) return;

        if (!HasRequiredModelFiles(modelDir))
        {
            StatusReported?.Invoke(CapriPhrases.GigaAmModelMissing, "ERROR");
            return;
        }

        StatusReported?.Invoke(CapriPhrases.GigaAmInitializing, "INIT");
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = SampleRate;
        config.FeatConfig.FeatureDim = 64;
        config.ModelConfig.NeMoCtc.Model = modelPath;
        config.ModelConfig.Tokens = tokensPath;
        config.ModelConfig.ModelType = "nemo_ctc";
        config.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 4, 1, 2);
        config.ModelConfig.Provider = "cpu";
        config.DecodingMethod = "greedy_search";

        _recognizer = new OfflineRecognizer(config);

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke(CapriPhrases.NoMicrophone, "WARN");
            return;
        }

        _segmentQueue = new BlockingCollection<float[]>(boundedCapacity: 4);
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Factory.StartNew(
            () => ProcessSegmentsLoop(_workerCts.Token),
            _workerCts.Token,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn { DeviceNumber = deviceIndex, WaveFormat = new WaveFormat(SampleRate, 16, 1) };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.GigaAmReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_isDisposed || _segmentQueue == null || e.BytesRecorded < 2) return;

        int sampleCount = e.BytesRecorded / 2;
        if (_chunkBuffer.Length < sampleCount) _chunkBuffer = new float[sampleCount];
        double sumSq = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(e.Buffer, i * 2);
            float normalized = sample / 32768f;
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

        if (_speechBuffer.Count >= MinSpeechSamples)
        {
            var segment = _speechBuffer.ToArray();
            _segmentQueue?.TryAdd(segment);
        }

        _speechBuffer.Clear();
    }

    private void ProcessSegmentsLoop(CancellationToken ct)
    {
        if (_segmentQueue == null || _recognizer == null) return;
        try { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; } catch { }

        try
        {
            foreach (var segment in _segmentQueue.GetConsumingEnumerable(ct))
            {
                if (ct.IsCancellationRequested || _isDisposed) break;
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
        if (_isDisposed) return;
        _isDisposed = true;

        _waveIn?.StopRecording();
        _waveIn?.Dispose();
        _segmentQueue?.CompleteAdding();
        _workerCts?.Cancel();
        try { _workerTask?.Wait(500); } catch { }
        _workerCts?.Dispose();
        _segmentQueue?.Dispose();
        _recognizer?.Dispose();
    }
}