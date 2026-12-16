using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface ICalendarService
{
    event Action? Changed;
    IReadOnlyList<CalendarEvent> GetAll();
    CalendarEvent? GetById(Guid id);
    CalendarEvent Add(string title, string? notes, DateTime startAt, DateTime? endAt,
        CalendarRecurrence recurrence, int remindBeforeMinutes);
    bool Update(Guid id, string title, string? notes, DateTime startAt, DateTime? endAt,
        CalendarRecurrence recurrence, int remindBeforeMinutes);
    bool Delete(Guid id);
    IReadOnlyList<CalendarOccurrence> GetOccurrences(DateTime fromInclusive, DateTime toInclusive);
    DateTime? GetNextOccurrenceStart(Guid eventId, DateTime fromInclusive);
    bool MarkAlerted(Guid id, DateTime occurrenceStart);
    bool SnoozeOccurrence(Guid id, DateTime occurrenceStart, TimeSpan delay);
}

public sealed class CalendarService : ICalendarService
{
    private static readonly string DefaultFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ProjectCapricorn", "calendar.json");

    private static readonly JsonSerializerOptions SaveOptions = new() { WriteIndented = true };

    private static readonly JsonSerializerOptions LoadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public const int MaxRemindBeforeMinutes = 7 * 24 * 60;
    private const int MaxOccurrencesPerExpand = 10_000;

    private readonly string _file;
    private readonly Func<DateTime> _clock;
    private readonly object _lock = new();
    private readonly List<CalendarEvent> _events;

    public CalendarService() : this(DefaultFile, () => DateTime.Now) { }

    public CalendarService(string filePath) : this(filePath, () => DateTime.Now) { }

    public CalendarService(string filePath, Func<DateTime> clock)
    {
        _file = filePath ?? throw new ArgumentNullException(nameof(filePath));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _events = Load();
    }

    public event Action? Changed;

    public static string DefaultFilePath => DefaultFile;

    public IReadOnlyList<CalendarEvent> GetAll()
    {
        lock (_lock)
        {
            return _events
                .OrderBy(item => item.StartAt)
                .ThenBy(item => item.Title, StringComparer.OrdinalIgnoreCase)
                .Select(Clone)
                .ToList();
        }
    }

    public CalendarEvent? GetById(Guid id)
    {
        lock (_lock)
        {
            CalendarEvent? item = _events.FirstOrDefault(candidate => candidate.Id == id);
            return item is null ? null : Clone(item);
        }
    }

    public CalendarEvent Add(string title, string? notes, DateTime startAt, DateTime? endAt,
        CalendarRecurrence recurrence, int remindBeforeMinutes)
    {
        var item = new CalendarEvent
        {
            Id = Guid.NewGuid(),
            Title = RequireTitle(title),
            Notes = NormalizeNotes(notes),
            StartAt = ReminderService.AsLocalWall(startAt),
            EndAt = endAt is null ? null : ReminderService.AsLocalWall(endAt.Value),
            Recurrence = RequireDefined(recurrence),
            RemindBeforeMinutes = RequireRemindBefore(remindBeforeMinutes),
            CreatedAt = ReminderService.AsLocalWall(_clock())
        };
        RequireValidRange(item);

        lock (_lock)
        {
            _events.Add(item);
            SaveLocked();
        }

        Changed?.Invoke();
        return Clone(item);
    }

    public bool Update(Guid id, string title, string? notes, DateTime startAt, DateTime? endAt,
        CalendarRecurrence recurrence, int remindBeforeMinutes)
    {
        string cleanTitle = RequireTitle(title);
        DateTime cleanStart = ReminderService.AsLocalWall(startAt);
        DateTime? cleanEnd = endAt is null ? null : ReminderService.AsLocalWall(endAt.Value);
        CalendarRecurrence cleanRecurrence = RequireDefined(recurrence);
        int cleanRemindBefore = RequireRemindBefore(remindBeforeMinutes);
        RequireValidRange(cleanStart, cleanEnd);

        bool changed = false;
        lock (_lock)
        {
            CalendarEvent? item = _events.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) return false;

            item.Title = cleanTitle;
            item.Notes = NormalizeNotes(notes);
            item.StartAt = cleanStart;
            item.EndAt = cleanEnd;
            item.Recurrence = cleanRecurrence;
            item.RemindBeforeMinutes = cleanRemindBefore;
            item.LastAlertedOccurrenceStart = null;
            item.SnoozedOccurrenceStart = null;
            item.SnoozedUntil = null;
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
            int index = _events.FindIndex(candidate => candidate.Id == id);
            if (index < 0) return false;

            _events.RemoveAt(index);
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public IReadOnlyList<CalendarOccurrence> GetOccurrences(DateTime fromInclusive, DateTime toInclusive)
    {
        List<CalendarEvent> snapshot;
        lock (_lock)
        {
            snapshot = _events.Select(Clone).ToList();
        }

        var result = new List<CalendarOccurrence>();
        foreach (CalendarEvent item in snapshot)
        {
            result.AddRange(Expand(item, fromInclusive, toInclusive));
        }

        return result
            .OrderBy(occurrence => occurrence.OccurrenceStart)
            .ThenBy(occurrence => occurrence.Event.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public DateTime? GetNextOccurrenceStart(Guid eventId, DateTime fromInclusive)
    {
        CalendarEvent? item = GetById(eventId);
        if (item is null) return null;
        return FirstOccurrenceAtOrAfter(item, ReminderService.AsLocalWall(fromInclusive));
    }

    public bool MarkAlerted(Guid id, DateTime occurrenceStart)
    {
        bool changed = false;
        lock (_lock)
        {
            CalendarEvent? item = _events.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) return false;

            item.LastAlertedOccurrenceStart = ReminderService.AsLocalWall(occurrenceStart);
            item.SnoozedOccurrenceStart = null;
            item.SnoozedUntil = null;
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    public bool SnoozeOccurrence(Guid id, DateTime occurrenceStart, TimeSpan delay)
    {
        if (delay < TimeSpan.FromMinutes(1)) delay = TimeSpan.FromMinutes(1);
        bool changed = false;
        lock (_lock)
        {
            CalendarEvent? item = _events.FirstOrDefault(candidate => candidate.Id == id);
            if (item is null) return false;

            item.SnoozedOccurrenceStart = ReminderService.AsLocalWall(occurrenceStart);
            item.SnoozedUntil = ReminderService.AsLocalWall(_clock()).Add(delay);
            SaveLocked();
            changed = true;
        }

        if (changed) Changed?.Invoke();
        return changed;
    }

    internal static IReadOnlyList<CalendarOccurrence> Expand(
        CalendarEvent item, DateTime fromInclusive, DateTime toInclusive)
    {
        DateTime from = ReminderService.AsLocalWall(fromInclusive);
        DateTime to = ReminderService.AsLocalWall(toInclusive);
        var result = new List<CalendarOccurrence>();
        if (to < from) return result;

        TimeSpan duration = item.EffectiveEndAt - item.StartAt;
        DateTime? current = FirstOccurrenceAtOrAfter(item, from);
        while (current is { } start && start <= to && result.Count < MaxOccurrencesPerExpand)
        {
            result.Add(new CalendarOccurrence(Clone(item), start, start.Add(duration)));
            current = NextOccurrenceAfter(item, start);
        }

        return result;
    }

    internal static DateTime? FirstOccurrenceAtOrAfter(CalendarEvent item, DateTime fromInclusive)
    {
        DateTime from = ReminderService.AsLocalWall(fromInclusive);
        if (item.Recurrence == CalendarRecurrence.None)
        {
            return item.StartAt >= from ? item.StartAt : null;
        }
        int index = EstimateIndex(item, from);
        DateTime current = OccurrenceAt(item, index);
        int guard = 0;
        while (current < from && guard++ < 4)
        {
            index++;
            current = OccurrenceAt(item, index);
        }

        while (index > 0 && guard++ < 8)
        {
            DateTime previous = OccurrenceAt(item, index - 1);
            if (previous < from) break;
            index--;
            current = previous;
        }

        return current;
    }

    private static DateTime? NextOccurrenceAfter(CalendarEvent item, DateTime currentStart)
    {
        if (item.Recurrence == CalendarRecurrence.None) return null;
        // Индекс текущего вхождения восстанавливаем грубой оценкой от базы и шагаем вперёд.
        int index = EstimateIndex(item, currentStart);
        DateTime current = OccurrenceAt(item, index);
        int guard = 0;
        while (current < currentStart && guard++ < 4)
        {
            index++;
            current = OccurrenceAt(item, index);
        }

        while (current.Equals(currentStart) && guard++ < 64)
        {
            index++;
            current = OccurrenceAt(item, index);
        }

        return current > currentStart ? current : null;
    }

    private static int EstimateIndex(CalendarEvent item, DateTime target)
    {
        if (target <= item.StartAt) return 0;
        return item.Recurrence switch
        {
            CalendarRecurrence.Daily => (int)(target.Date - item.StartAt.Date).TotalDays,
            CalendarRecurrence.Weekly => (int)(target.Date - item.StartAt.Date).TotalDays / 7,
            CalendarRecurrence.Monthly => (target.Year - item.StartAt.Year) * 12 + (target.Month - item.StartAt.Month),
            _ => 0
        };
    }

    private static DateTime OccurrenceAt(CalendarEvent item, int index) => item.Recurrence switch
    {
        CalendarRecurrence.Daily => item.StartAt.AddDays(index),
        CalendarRecurrence.Weekly => item.StartAt.AddDays(checked(index * 7)),
        CalendarRecurrence.Monthly => item.StartAt.AddMonths(index),
        _ => item.StartAt
    };

    private static string RequireTitle(string title)
    {
        string cleanTitle = (title ?? string.Empty).Trim();
        if (cleanTitle.Length == 0)
            throw new ArgumentException("Название события не может быть пустым.", nameof(title));
        return cleanTitle;
    }

    private static string? NormalizeNotes(string? notes)
    {
        string? trimmed = notes?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    private static CalendarRecurrence RequireDefined(CalendarRecurrence recurrence) =>
        Enum.IsDefined(recurrence)
            ? recurrence
            : throw new ArgumentOutOfRangeException(nameof(recurrence), recurrence, "Неизвестный тип повтора события календаря.");

    private static int RequireRemindBefore(int remindBeforeMinutes) =>
        remindBeforeMinutes is >= 0 and <= MaxRemindBeforeMinutes
            ? remindBeforeMinutes
            : throw new ArgumentOutOfRangeException(nameof(remindBeforeMinutes), remindBeforeMinutes,
                "Время раннего напоминания события вне допустимого диапазона.");

    private static void RequireValidRange(CalendarEvent item) => RequireValidRange(item.StartAt, item.EndAt);

    private static void RequireValidRange(DateTime startAt, DateTime? endAt)
    {
        if (endAt is { } end && end < startAt)
            throw new ArgumentException("Окончание события раньше его начала.", nameof(endAt));
    }

    internal static CalendarEvent Clone(CalendarEvent item) => new()
    {
        Id = item.Id,
        Title = item.Title,
        Notes = item.Notes,
        StartAt = item.StartAt,
        EndAt = item.EndAt,
        Recurrence = item.Recurrence,
        RemindBeforeMinutes = item.RemindBeforeMinutes,
        CreatedAt = item.CreatedAt,
        LastAlertedOccurrenceStart = item.LastAlertedOccurrenceStart,
        SnoozedOccurrenceStart = item.SnoozedOccurrenceStart,
        SnoozedUntil = item.SnoozedUntil
    };

    private List<CalendarEvent> Load()
    {
        if (!File.Exists(_file)) return [];

        try
        {
            string json = File.ReadAllText(_file);
            List<CalendarEvent>? items = JsonSerializer.Deserialize<List<CalendarEvent>>(json, LoadOptions);
            if (items is not null && IsValid(items)) return items;
        }
        catch
        {
            // Повреждённый файл не мигрируем: сбрасываем к пустому списку ниже
        }

        var empty = new List<CalendarEvent>();
        WriteFile(empty);
        return empty;
    }

    private static bool IsValid(List<CalendarEvent> items) =>
        items.All(item =>
            item is not null &&
            item.Id != Guid.Empty &&
            !string.IsNullOrWhiteSpace(item.Title) &&
            Enum.IsDefined(item.Recurrence) &&
            item.RemindBeforeMinutes is >= 0 and <= MaxRemindBeforeMinutes &&
            (item.EndAt is null || item.EndAt.Value >= item.StartAt)) &&
        items.Select(item => item.Id).Distinct().Count() == items.Count;

    private void SaveLocked() => WriteFile(_events);

    private void WriteFile(List<CalendarEvent> items)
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
