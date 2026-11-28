using System.IO;
using System.Text.Json;
using NAudio.Wave;
using Vosk;

namespace ProjectCapricorn.Services;

public class VoskSpeechRecognitionService : ISpeechRecognitionService
{
    private const string ModelDownloadUrl = "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip";
    private const string ModelFolderName = "vosk-model-small-ru-0.22";

    private Model? _model;
    private VoskRecognizer? _recognizer;
    private WaveIn? _waveIn;
    private readonly int _deviceNumber;
    private bool _isDisposed;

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
            StatusReported?.Invoke("Загрузка модели русской речи (~45 МБ)...", "DOWNLOAD");
            await DownloadAndExtractModelAsync(modelDir, ct);
        }

        if (!Directory.Exists(modelDir))
        {
            StatusReported?.Invoke("Модель речи не найдена. Распознавание отключено.", "ERROR");
            return;
        }

        StatusReported?.Invoke("Инициализация распознавателя...", "INIT");
        Vosk.Vosk.SetLogLevel(-1);

        _model = new Model(modelDir);
        _recognizer = new VoskRecognizer(_model, 16000.0f);
        _recognizer.SetMaxAlternatives(0);
        _recognizer.SetWords(false);

        if (WaveIn.DeviceCount == 0)
        {
            StatusReported?.Invoke("Микрофон не обнаружен. Голосовой ввод недоступен.", "WARN");
            return;
        }

        int deviceIndex = _deviceNumber >= 0 && _deviceNumber < WaveIn.DeviceCount ? _deviceNumber : 0;
        _waveIn = new WaveIn
        {
            DeviceNumber = deviceIndex,
            WaveFormat = new WaveFormat(16000, 16, 1)
        };
        _waveIn.DataAvailable += OnAudioDataAvailable;
        _waveIn.StartRecording();

        StatusReported?.Invoke("Голосовой модуль готов. Скажите «Капри»...", "READY");
    }
    private void OnAudioDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_recognizer == null || _isDisposed) return;

        if (_recognizer.AcceptWaveform(e.Buffer, e.BytesRecorded))
        {
            string json = _recognizer.Result();
            string text = ExtractTextFromJson(json);
            if (!string.IsNullOrWhiteSpace(text))
            {
                SpeechRecognized?.Invoke(text);
            }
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
            StatusReported?.Invoke($"Сбой загрузки модели: {ex.Message}", "ERROR");
        }
    }

    public void Dispose()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        _waveIn?.StopRecording();
        _waveIn?.Dispose();
        _recognizer?.Dispose();
        _model?.Dispose();
    }
}
