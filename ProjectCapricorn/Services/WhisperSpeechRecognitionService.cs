using System.Collections.Concurrent;
using System.IO;
using NAudio.Wave;
using Whisper.net;
using Whisper.net.Ggml;

namespace ProjectCapricorn.Services;

public sealed class WhisperSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelFileName = "ggml-base-q5_1.bin";
    private const int SampleRate = 16000;
    private const float SpeechRmsThreshold = 0.015f;
    private const int SilenceFlushMs = 700;
    private const int MinSpeechSamples = SampleRate / 3; // ~330 ms
    private const int MaxSpeechSamples = SampleRate * 12; // 12 sec

    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private WaveIn? _waveIn;
    private BlockingCollection<float[]>? _segmentQueue;
    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;

    private readonly List<float> _speechBuffer = new();
    private readonly int _deviceNumber;
    private bool _isSpeaking;
    private int _silenceMs;
    private bool _isDisposed;

    public WhisperSpeechRecognitionService(int deviceNumber = 0)
    {
        _deviceNumber = deviceNumber;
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
            StatusReported?.Invoke("Загрузка модели Whisper (~57 МБ)...", "DOWNLOAD");
            await DownloadModelAsync(modelPath, ct);
        }

        if (ct.IsCancellationRequested || _isDisposed) return;

        if (!File.Exists(modelPath))
        {
            StatusReported?.Invoke("Модель Whisper не найдена. Распознавание отключено.", "ERROR");
            return;
        }

        StatusReported?.Invoke("Инициализация Whisper...", "INIT");
        _factory = WhisperFactory.FromPath(modelPath);
        _processor = _factory.CreateBuilder()
            .WithLanguage("ru")
            .Build();

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke("Микрофон не обнаружен. Голосовой ввод недоступен.", "WARN");
            return;
        }

        _segmentQueue = new BlockingCollection<float[]>(boundedCapacity: 8);
        _workerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _workerTask = Task.Run(() => ProcessSegmentsLoop(_workerCts.Token), _workerCts.Token);

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn { DeviceNumber = deviceIndex, WaveFormat = new WaveFormat(SampleRate, 16, 1) };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke("Whisper готов. Скажите «Капри»...", "READY");
    }

    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_isDisposed || _segmentQueue == null || e.BytesRecorded < 2) return;

        int sampleCount = e.BytesRecorded / 2;
        double sumSq = 0;
        var chunk = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            short sample = BitConverter.ToInt16(e.Buffer, i * 2);
            float normalized = sample / 32768f;
            chunk[i] = normalized;
            sumSq += normalized * normalized;
        }

        float rms = (float)Math.Sqrt(sumSq / sampleCount);
        int chunkMs = (sampleCount * 1000) / SampleRate;

        if (rms >= SpeechRmsThreshold)
        {
            _isSpeaking = true;
            _silenceMs = 0;
            _speechBuffer.AddRange(chunk);
        }
        else if (_isSpeaking)
        {
            _silenceMs += chunkMs;
            _speechBuffer.AddRange(chunk);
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

    private async Task ProcessSegmentsLoop(CancellationToken ct)
    {
        if (_segmentQueue == null || _processor == null) return;

        foreach (var segment in _segmentQueue.GetConsumingEnumerable(ct))
        {
            if (ct.IsCancellationRequested || _isDisposed) break;
            try
            {
                await foreach (var result in _processor.ProcessAsync(segment, ct))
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
                StatusReported?.Invoke($"Ошибка Whisper: {ex.Message}", "ERROR");
            }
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
            StatusReported?.Invoke($"Сбой загрузки Whisper: {ex.Message}", "ERROR");
        }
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
        _processor?.Dispose();
        _factory?.Dispose();
    }
}
