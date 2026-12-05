using System.Buffers;
using System.IO;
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
    private const int SampleRate = SpeechAudioPipeline.DefaultSampleRate;

    private OfflineRecognizer? _recognizer;
    private WaveIn? _waveIn;
    private Channel<(float[] Buffer, int Length)>? _segmentChannel;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;

    private readonly VoiceActivitySegmentBuffer _vadBuffer = new();
    private float[] _decodeBuffer = [];
    private readonly int _deviceNumber;
    private readonly Lock _nativeLock = new();
    private float _microphoneGain;
    private int _isDisposed;

    public GigaAmSpeechRecognitionService(int deviceNumber = 0, float microphoneGain = 1.0f)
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

        _segmentChannel = SpeechAudioPipeline.CreatePooledChannel<float>(4);
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Run(() => ProcessSegmentsLoopAsync(_workerCts.Token), _workerCts.Token);

        _waveIn = SpeechAudioPipeline.CreateWaveIn(_deviceNumber, SampleRate);
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.GigaAmReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _isDisposed) == 1 || _segmentChannel == null) return;
        _vadBuffer.ProcessPcm16(e.Buffer, e.BytesRecorded, _segmentChannel.Writer, Volatile.Read(ref _microphoneGain));
    }

    private async Task ProcessSegmentsLoopAsync(CancellationToken ct)
    {
        if (_segmentChannel == null || _recognizer == null) return;

        try
        {
            await foreach (var (segment, length) in _segmentChannel.Reader.ReadAllAsync(ct))
            {
                try
                {
                    if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) break;
                    if (_decodeBuffer.Length != length) _decodeBuffer = new float[length];
                    Array.Copy(segment, 0, _decodeBuffer, 0, length);

                    using var stream = _recognizer.CreateStream();
                    stream.AcceptWaveform(SampleRate, _decodeBuffer);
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
                finally
                {
                    ArrayPool<float>.Shared.Return(segment);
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
        SpeechAudioPipeline.DrainPooledChannel(_segmentChannel);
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