using System.IO;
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
    private readonly object _sync = new();
    private float[] _sampleBuffer = [];
    private readonly int _deviceNumber;
    private bool _isDisposed;

    public SherpaSpeechRecognitionService(int deviceNumber = 0)
    {
        _deviceNumber = deviceNumber;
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

        if (ct.IsCancellationRequested || _isDisposed) return;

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

        _recognizer = new OnlineRecognizer(config);
        _stream = _recognizer.CreateStream();

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke(CapriPhrases.NoMicrophone, "WARN");
            return;
        }

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn { DeviceNumber = deviceIndex, WaveFormat = new WaveFormat(16000, 16, 1) };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.SherpaReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_isDisposed || _recognizer == null || _stream == null || e.BytesRecorded < 2) return;

        int sampleCount = e.BytesRecorded / 2;
        if (_sampleBuffer.Length != sampleCount) _sampleBuffer = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            _sampleBuffer[i] = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f;
        }

        lock (_sync)
        {
            if (_isDisposed || _recognizer == null || _stream == null) return;
            _stream.AcceptWaveform(16000, _sampleBuffer);
            while (_recognizer.IsReady(_stream))
            {
                _recognizer.Decode(_stream);
            }

            if (_recognizer.IsEndpoint(_stream))
            {
                string text = _recognizer.GetResult(_stream).Text?.Trim() ?? string.Empty;
                _recognizer.Reset(_stream);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    SpeechRecognized?.Invoke(text);
                }
            }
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
        if (_isDisposed) return;
        _isDisposed = true;

        _waveIn?.StopRecording();
        _waveIn?.Dispose();
        _waveIn = null;

        lock (_sync)
        {
            _stream?.Dispose();
            _recognizer?.Dispose();
            _stream = null;
            _recognizer = null;
        }
    }
}
