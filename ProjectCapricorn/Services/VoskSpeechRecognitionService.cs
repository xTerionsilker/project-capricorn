using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using NAudio.Wave;
using Vosk;

namespace ProjectCapricorn.Services;

public class VoskSpeechRecognitionService : IDisposable
{
    private const string ModelDownloadUrl = "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip";
    private const string ModelFolderName = "vosk-model-small-ru-0.22";

    private Model? _model;
    private VoskRecognizer? _recognizer;
    private WaveIn? _waveIn;
    private bool _isDisposed;

    public event Action<string>? SpeechRecognized;
    public event Action<string, string>? StatusReported;

    public string GetModelDirectory()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "ProjectCapricorn", "models", ModelFolderName);
    }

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

        _waveIn = new WaveIn
        {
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
        Directory.CreateDirectory(parentDir);
        string zipPath = Path.Combine(parentDir, "model.zip");

        try
        {
            using var client = new HttpClient();
            var response = await client.GetAsync(ModelDownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using (var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                await response.Content.CopyToAsync(fileStream, ct);
            }

            ZipFile.ExtractToDirectory(zipPath, parentDir, overwriteFiles: true);
            File.Delete(zipPath);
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
