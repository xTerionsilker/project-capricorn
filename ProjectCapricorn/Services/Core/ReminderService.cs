using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IReminderService
{
    event Action? Changed;
    IReadOnlyList<ReminderItem> GetAll(bool includeCompleted = false);
    ReminderItem? GetById(Guid id);
    ReminderItem Add(string title, DateTime dueAt);
    bool Update(Guid id, string title, DateTime dueAt);
    bool Delete(Guid id);
    bool Complete(Guid id);
    bool Snooze(Guid id, TimeSpan delay);
    bool MarkFired(Guid id);
}

public sealed class ReminderService : IReminderService
{
    private static readonly string DefaultFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ProjectCapricorn", "reminders.json");

    private static readonly JsonSerializerOptions SaveOptions = new() { WriteIndented = true };

    private static readonly JsonSerializerOptions LoadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string _file;
    private readonly Func<DateTime> _clock;
    private readonly object _lock = new();
    private readonly List<ReminderItem> _items;

    public ReminderService() : this(DefaultFile, () => DateTime.Now) { }

    public ReminderService(string filePath) : this(filePath, () => DateTime.Now) { }

    public ReminderService(string filePath, Func<DateTime> clock)
    {
        _file = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _items = Load();
    }

    public event Action? Changed;

    public static string DefaultFilePath => DefaultFile;

    public IReadOnlyList<ReminderItem> GetAll(bool includeCompleted = false)
    {
        lock (_lock)
        {
            return _items
                .Where(item => includeCompleted || !item.IsCompleted)
                .OrderBy(item => item.EffectiveDueAt)
                .ThenBy(item => item.CreatedAt)
                .Select(Clone)
                .ToList();
        }
    }

    public ReminderItem? GetById(Guid id)
    {
        lock (_lock)
        {
            ReminderItem? item = _items.FirstOrDefault(candidate => candidate.Id == id);
            return item is null ? null : Clone(item);
        }
    }

    public ReminderItem Add(string title, DateTime dueAt)
    {
        string cleanTitle = RequireTitle(title);
        var item = new ReminderItem
        {
            Id = Guid.NewGuid(),
            Title = cleanTitle,
            DueAt = AsLocalWall(dueAt),
            CreatedAt = AsLocalWall(_clock())
        };

        lock (_lock)
        {
            _items.Add(item);
            SaveLocked();
        }

        Changed?.Invoke();
        return Clone(item);
    }

    public bool Update(Guid id, string title, DateTime dueAt)
    {
        string cleanTitle = RequireTitle(title);
        bool changed = false;
        lock (_lock)
        {
            ReminderItem? item = _items.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) return false;

            item.Title = cleanTitle;
            item.DueAt = AsLocalWall(dueAt);
            item.SnoozedUntil = null;
            item.IsCompleted = false;
            item.CompletedAt = null;
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public bool Delete(Guid id)
    {
        bool changed = false;
        lock (_lock)
        {
            int index = _items.FindIndex(candidate => candidate.Id == id);
            if (index < 0) return false;

            _items.RemoveAt(index);
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public bool Complete(Guid id)
    {
        bool changed = false;
        lock (_lock)
        {
            ReminderItem? item = _items.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null || item.IsCompleted) return false;

            item.IsCompleted = true;
            item.CompletedAt = AsLocalWall(_clock());
            item.SnoozedUntil = null;
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public bool Snooze(Guid id, TimeSpan delay)
    {
        if (delay < TimeSpan.FromMinutes(1)) delay = TimeSpan.FromMinutes(1);
        bool changed = false;
        lock (_lock)
        {
            ReminderItem? item = _items.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null || item.IsCompleted) return false;

            item.SnoozedUntil = AsLocalWall(_clock()).Add(delay);
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public bool MarkFired(Guid id)
    {
        bool changed = false;
        lock (_lock)
        {
            ReminderItem? item = _items.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null || item.IsCompleted) return false;

            item.LastFiredAt = AsLocalWall(_clock());
            item.FireCount++;
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    internal static DateTime AsLocalWall(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Unspecified);

    private static string RequireTitle(string title)
    {
        string cleanTitle = (title ?? string.Empty).Trim();
        if (cleanTitle.Length == 0)
            throw new ArgumentException("Название напоминания не может быть пустым.", nameof(title));
        return cleanTitle;
    }

    private static ReminderItem Clone(ReminderItem item) => new()
    {
        Id = item.Id,
        Title = item.Title,
        DueAt = item.DueAt,
        CreatedAt = item.CreatedAt,
        IsCompleted = item.IsCompleted,
        CompletedAt = item.CompletedAt,
        SnoozedUntil = item.SnoozedUntil,
        LastFiredAt = item.LastFiredAt,
        FireCount = item.FireCount
    };

    private List<ReminderItem> Load()
    {
        if (!File.Exists(_file)) return [];

        try
        {
            string json = File.ReadAllText(_file);
            List<ReminderItem>? items = JsonSerializer.Deserialize<List<ReminderItem>>(json, LoadOptions);
            if (items is not null && IsValid(items)) return items;
        }
        catch
        {
            // Повреждённый файл не мигрируем: сбрасываем к пустому списку ниже
        }

        var empty = new List<ReminderItem>();
        WriteFile(empty);
        return empty;
    }

    private static bool IsValid(List<ReminderItem> items) =>
        items.All(item =>
            item is not null &&
            item.Id != Guid.Empty &&
            !string.IsNullOrWhiteSpace(item.Title)) &&
        items.Select(item => item.Id).Distinct().Count() == items.Count;

    private void SaveLocked() => WriteFile(_items);

    private void WriteFile(List<ReminderItem> items)
    {
        try
        {
            string? folder = Path.GetDirectoryName(_file);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            string json = JsonSerializer.Serialize(items, SaveOptions);
            File.WriteAllText(_file, json);
        }
        catch
        {
            // Ошибки сохранения не должны ломать работу приложения
        }
    }
}
