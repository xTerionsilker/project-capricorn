using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ProjectCapricorn.Services;

public sealed class VoiceAliasEntry
{
    public string Transcript { get; set; } = string.Empty;
    public string IntentId { get; set; } = string.Empty;
}

public interface IVoiceAliasMemoryService
{
    string? TryMatch(string normalizedTranscript);
    void Learn(string normalizedTranscript, string intentId);
    IReadOnlyList<VoiceAliasEntry> Entries { get; }
}

// Запоминает, как пользователь фактически произносит команды: нечётко распознанный
// транскрипт сохраняется и в следующий раз срабатывает сразу. Отдельный файл рядом
// с reminders.json/calendar.json; сброс настроек его не трогает, полное удаление — сносит.
public sealed class VoiceAliasMemoryService : IVoiceAliasMemoryService
{
    public const int MaxEntries = 200;

    private static readonly string DefaultFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ProjectCapricorn", "voice_aliases.json");

    private static readonly JsonSerializerOptions SaveOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions LoadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string _file;
    private readonly object _lock = new();
    private readonly List<VoiceAliasEntry> _entries;

    public VoiceAliasMemoryService() : this(DefaultFile) { }

    public VoiceAliasMemoryService(string filePath)
    {
        _file = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _entries = Load();
    }

    public static string DefaultFilePath => DefaultFile;

    public IReadOnlyList<VoiceAliasEntry> Entries
    {
        get
        {
            lock (_lock)
            {
                return _entries.Select(Clone).ToList();
            }
        }
    }

    public string? TryMatch(string normalizedTranscript)
    {
        if (string.IsNullOrWhiteSpace(normalizedTranscript)) return null;

        string key = VoiceTextNormalizer.Normalize(normalizedTranscript);
        lock (_lock)
        {
            return _entries.FirstOrDefault(entry => entry.Transcript == key)?.IntentId;
        }
    }

    public void Learn(string normalizedTranscript, string intentId)
    {
        if (string.IsNullOrWhiteSpace(normalizedTranscript) || string.IsNullOrWhiteSpace(intentId)) return;

        string key = VoiceTextNormalizer.Normalize(normalizedTranscript);
        if (key.Length == 0) return;

        lock (_lock)
        {
            VoiceAliasEntry? existing = _entries.FirstOrDefault(entry => entry.Transcript == key);
            if (existing != null)
            {
                if (existing.IntentId == intentId) return;
                existing.IntentId = intentId;
                SaveLocked();
                return;
            }

            _entries.Add(new VoiceAliasEntry { Transcript = key, IntentId = intentId });
            while (_entries.Count > MaxEntries)
            {
                _entries.RemoveAt(0);
            }

            SaveLocked();
        }
    }

    private List<VoiceAliasEntry> Load()
    {
        if (!File.Exists(_file)) return [];

        try
        {
            string json = File.ReadAllText(_file);
            List<VoiceAliasEntry>? entries = JsonSerializer.Deserialize<List<VoiceAliasEntry>>(json, LoadOptions);
            if (entries != null
                && entries.All(entry => entry != null
                    && !string.IsNullOrWhiteSpace(entry.Transcript)
                    && !string.IsNullOrWhiteSpace(entry.IntentId)))
            {
                return entries
                    .Select(entry => new VoiceAliasEntry
                    {
                        Transcript = VoiceTextNormalizer.Normalize(entry.Transcript),
                        IntentId = entry.IntentId
                    })
                    .Where(entry => entry.Transcript.Length > 0)
                    .TakeLast(MaxEntries)
                    .ToList();
            }
        }
        catch
        {
            // Повреждённый файл не мигрируем: старт с пустой памяти, следующая запись перезапишет
        }

        return [];
    }

    private void SaveLocked()
    {
        try
        {
            string? folder = Path.GetDirectoryName(_file);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            string json = JsonSerializer.Serialize(_entries, SaveOptions);
            File.WriteAllText(_file, json);
        }
        catch
        {
            // Ошибки сохранения памяти алиасов не должны ломать распознавание
        }
    }

    private static VoiceAliasEntry Clone(VoiceAliasEntry entry) =>
        new() { Transcript = entry.Transcript, IntentId = entry.IntentId };
}
