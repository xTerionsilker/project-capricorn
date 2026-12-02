using System.Buffers;
using System.IO;
using System.Text.Json;
using System.Threading.Channels;
using NAudio.Wave;
using ProjectCapricorn.Constants;
using Vosk;

namespace ProjectCapricorn.Services;

public class VoskSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelDownloadUrl = "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip";
    private const string ModelFolderName = "vosk-model-small-ru-0.22";

    private Model? _model;
    private VoskRecognizer? _recognizer;
    private WaveIn? _waveIn;
    private Channel<(byte[] Buffer, int Length)>? _audioChannel;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;
    private readonly int _deviceNumber;
    private readonly Lock _nativeLock = new();
    private int _isDisposed;

    public VoskSpeechRecognitionService(int deviceNumber = 0)
    {
        _deviceNumber = deviceNumber;
    }

    public event Action<string>? SpeechRecognized;
    public event Action<string, string>? StatusReported;

    public string GetModelDirectory() => Path.Combine(ModelDownloadHelper.GetModelsRoot(), ModelFolderName);

    public async Task InitializeAndStartAsync(CancellationToken ct = default)
    {
        string modelDir = GetModelDirectory();

        if (!Directory.Exists(modelDir))
        {
            StatusReported?.Invoke(CapriPhrases.VoskDownloading, "DOWNLOAD");
            await DownloadAndExtractModelAsync(modelDir, ct);
        }

        if (!Directory.Exists(modelDir))
        {
            StatusReported?.Invoke(CapriPhrases.VoskModelMissing, "ERROR");
            return;
        }

        StatusReported?.Invoke(CapriPhrases.VoskInitializing, "INIT");
        await Task.Run(() =>
        {
            Vosk.Vosk.SetLogLevel(-1);
            var model = new Model(modelDir);
            var recognizer = new VoskRecognizer(model, 16000.0f);
            recognizer.SetMaxAlternatives(0);
            recognizer.SetWords(false);

            lock (_nativeLock)
            {
                if (Volatile.Read(ref _isDisposed) == 1)
                {
                    recognizer.Dispose();
                    model.Dispose();
                    return;
                }
                _model = model;
                _recognizer = recognizer;
            }
        }, ct);

        if (ct.IsCancellationRequested || Volatile.Read(ref _isDisposed) == 1) return;

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke(CapriPhrases.NoMicrophone, "WARN");
            return;
        }

        _audioChannel = Channel.CreateBounded<(byte[] Buffer, int Length)>(
            new BoundedChannelOptions(16)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = true
            },
            dropped => ArrayPool<byte>.Shared.Return(dropped.Buffer));
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Run(() => ProcessAudioLoopAsync(_workerCts.Token), _workerCts.Token);

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn
        {
            DeviceNumber = deviceIndex,
            WaveFormat = new WaveFormat(16000, 16, 1)
        };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke(CapriPhrases.VoskReady, "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (Volatile.Read(ref _isDisposed) == 1 || _audioChannel == null || e.BytesRecorded <= 0) return;

        byte[] rented = ArrayPool<byte>.Shared.Rent(e.BytesRecorded);
        Buffer.BlockCopy(e.Buffer, 0, rented, 0, e.BytesRecorded);
        if (!_audioChannel.Writer.TryWrite((rented, e.BytesRecorded)))
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private async Task ProcessAudioLoopAsync(CancellationToken ct)
    {
        if (_audioChannel == null || _recognizer == null) return;
        try
        {
            await foreach (var (buffer, length) in _audioChannel.Reader.ReadAllAsync(ct))
            {
                try
                {
                    if (Volatile.Read(ref _isDisposed) == 1) break;
                    if (_recognizer.AcceptWaveform(buffer, length))
                    {
                        string json = _recognizer.Result();
                        string text = ExtractTextFromJson(json);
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

    private static string ExtractTextFromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("text", out var textProp))
            {
                return textProp.GetString() ?? string.Empty;
            }
        }
        catch
        {
        }
        return string.Empty;
    }

    private async Task DownloadAndExtractModelAsync(string targetDir, CancellationToken ct)
    {
        string parentDir = Path.GetDirectoryName(targetDir)!;
        try
        {
            await ModelDownloadHelper.DownloadAndExtractZipAsync(ModelDownloadUrl, parentDir, ct);
        }
        catch (Exception ex)
        {
            StatusReported?.Invoke(CapriPhrases.VoskDownloadFailed(ex.Message), "ERROR");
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

        _audioChannel?.Writer.TryComplete();
        _workerCts?.Cancel();
        bool workerDone = _workerTask == null || _workerTask.IsCompleted;
        if (!workerDone)
        {
            try { workerDone = _workerTask!.Wait(1000); } catch { workerDone = true; }
        }
        if (_audioChannel != null)
        {
            while (_audioChannel.Reader.TryRead(out var leftover))
            {
                ArrayPool<byte>.Shared.Return(leftover.Buffer);
            }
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
        GC.SuppressFinalize(this);
    }

    private void DisposeNativeResources()
    {
        lock (_nativeLock)
        {
            _recognizer?.Dispose();
            _model?.Dispose();
            _recognizer = null;
            _model = null;
        }
    }
}
