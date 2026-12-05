using System.Buffers;
using System.IO;
using System.Threading.Channels;
using NAudio.Wave;
using ProjectCapricorn.Constants;
using Whisper.net;
using Whisper.net.Ggml;

namespace ProjectCapricorn.Services;

public sealed class WhisperSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelFileName = "ggml-base-q5_1.bin";

    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private WaveIn? _waveIn;
    private Channel<(float[] Buffer, int Length)>? _segmentChannel;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;

    private readonly VoiceActivitySegmentBuffer _vadBuffer = new();
    private readonly int _deviceNumber;
    private readonly Lock _nativeLock = new();
    private float _microphoneGain;
    private int _isDisposed;

    public WhisperSpeechRecognitionService(int deviceNumber = 0, float microphoneGain = 1.0f)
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

    public static string GetModelPath() =>
        Path.Combine(ModelDownloadHelper.GetModelsRoot(), "whisper", ModelFileName);

    public async Task InitializeAndStartAsync(CancellationToken ct = default)
    {
        string modelPath = GetModelPath();
        if (!File.Exists(modelPath))
        {
            StatusReported?.Invoke(CapriPhrases.WhisperDownloading, "DOWNLOAD");
            await DownloadModelAsync(modelPath, ct);
        }

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        if (!File.Exists(modelPath))
        {
            StatusReported?.Invoke(CapriPhrases.WhisperModelMissing, "ERROR");
            return;
        }

        StatusReported?.Invoke(CapriPhrases.WhisperInitializing, "INIT");
        await Task.Run(() =>
        {
            var factory = WhisperFactory.FromPath(modelPath);
            int threads = Math.Clamp(Environment.ProcessorCount / 4, 1, 2);
            var processor = factory.CreateBuilder()
                .WithLanguage("ru")
                .WithThreads(threads)
                .WithNoContext()
                .WithSingleSegment()
                .Build();

            lock (_nativeLock)
            {
                if (Volatile.Read(ref _isDisposed) == 1)
                {
                    processor.Dispose();
                    factory.Dispose();
                    return;
                }
                _factory = factory;
                _processor = processor;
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
        _workerTask = Task.Run(() => ProcessSegmentsLoop(_workerCts.Token), _workerCts.Token);

        _waveIn = SpeechAudioPipeline.CreateWaveIn(_deviceNumber);
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.WhisperReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _isDisposed) == 1 || _segmentChannel == null) return;
        _vadBuffer.ProcessPcm16(e.Buffer, e.BytesRecorded, _segmentChannel.Writer, Volatile.Read(ref _microphoneGain));
    }

    private async Task ProcessSegmentsLoop(CancellationToken ct)
    {
        if (_segmentChannel == null || _processor == null) return;

        try
        {
            await foreach (var (segment, length) in _segmentChannel.Reader.ReadAllAsync(ct))
            {
                try
                {
                    if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) break;
                    await foreach (var result in _processor.ProcessAsync(segment.AsMemory(0, length), ct))
                    {
                        string text = result.Text?.Trim() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(text) && !text.StartsWith('['))
                        {
                            SpeechRecognized?.Invoke(text);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    StatusReported?.Invoke(CapriPhrases.WhisperError(ex.Message), "ERROR");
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

    private async Task DownloadModelAsync(string destinationPath, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        string tempPath = destinationPath + ".tmp";
        try
        {
            await using var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(
                GgmlType.Base,
                QuantizationType.Q5_1,
                ct);
            await using var fileWriter = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await modelStream.CopyToAsync(fileWriter, ct);
            fileWriter.Close();
            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch (Exception ex)
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
            StatusReported?.Invoke(CapriPhrases.WhisperDownloadFailed(ex.Message), "ERROR");
        }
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
            _processor?.Dispose();
            _factory?.Dispose();
            _processor = null;
            _factory = null;
        }
    }
}
