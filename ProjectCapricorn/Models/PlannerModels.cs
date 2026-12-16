namespace ProjectCapricorn.Models;

public sealed class ReminderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public DateTime DueAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? SnoozedUntil { get; set; }
    public DateTime? LastFiredAt { get; set; }
    public int FireCount { get; set; }

    public DateTime EffectiveDueAt => SnoozedUntil ?? DueAt;
    public bool IsOverdue(DateTime now) => !IsCompleted && EffectiveDueAt < now;
}

public enum CalendarRecurrence
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    Monthly = 3
}

public sealed class CalendarEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public CalendarRecurrence Recurrence { get; set; } = CalendarRecurrence.None;
    public int RemindBeforeMinutes { get; set; } = 15;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAlertedOccurrenceStart { get; set; }
    public DateTime? SnoozedOccurrenceStart { get; set; }
    public DateTime? SnoozedUntil { get; set; }

    public DateTime EffectiveEndAt => EndAt ?? StartAt.AddHours(1);
}

public sealed record CalendarOccurrence(
    CalendarEvent Event,
    DateTime OccurrenceStart,
    DateTime OccurrenceEnd);

public enum PlannerAlertKind
{
    Reminder = 0,
    CalendarEvent = 1
}

public sealed record PlannerAlert(
    PlannerAlertKind Kind,
    Guid ItemId,
    string Title,
    string? Notes,
    DateTime ScheduledAt,
    DateTime? OccurrenceStart,
    bool IsOverdue);

public enum PlannerAlertResponse
{
    Acknowledge = 0,
    Snooze = 1
}

public static class CalendarRecurrenceInfo
{
    public static string GetLabel(CalendarRecurrence recurrence) => recurrence switch
    {
        CalendarRecurrence.None => "Без повтора",
        CalendarRecurrence.Daily => "Ежедневно",
        CalendarRecurrence.Weekly => "Еженедельно",
        CalendarRecurrence.Monthly => "Ежемесячно",
        _ => throw new ArgumentOutOfRangeException(nameof(recurrence), recurrence, "Неизвестный тип повтора события календаря.")
    };
}
