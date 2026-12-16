using System.Globalization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public static class PlannerAlertCalculator
{
    private static readonly TimeSpan MissedEventGrace = TimeSpan.FromHours(24);

    public static IReadOnlyList<PlannerAlert> GetDueAlerts(
        IReadOnlyList<ReminderItem> reminders,
        IReadOnlyList<CalendarEvent> events,
        DateTime now)
    {
        DateTime localNow = ReminderService.AsLocalWall(now);
        var result = new List<PlannerAlert>();

        foreach (ReminderItem reminder in reminders)
        {
            if (reminder.IsCompleted) continue;
            DateTime effectiveDue = reminder.EffectiveDueAt;
            if (effectiveDue > localNow) continue;

            result.Add(new PlannerAlert(
                PlannerAlertKind.Reminder,
                reminder.Id,
                reminder.Title,
                null,
                effectiveDue,
                null,
                effectiveDue < localNow));
        }

        DateTime windowFrom = localNow.Subtract(MissedEventGrace);
        DateTime windowTo = localNow.AddDays(1);
        foreach (CalendarEvent item in events)
        {
            foreach (CalendarOccurrence occurrence in CalendarService.Expand(item, windowFrom, windowTo))
            {
                DateTime occurrenceStart = occurrence.OccurrenceStart;
                if (item.LastAlertedOccurrenceStart == occurrenceStart) continue;

                bool isSnoozedOccurrence = item.SnoozedOccurrenceStart == occurrenceStart;
                bool isDue = isSnoozedOccurrence
                    ? item.SnoozedUntil is { } snoozedUntil && snoozedUntil <= localNow
                    : occurrenceStart.AddMinutes(-item.RemindBeforeMinutes) <= localNow;

                if (!isDue) continue;
                if (occurrenceStart < windowFrom) continue;

                result.Add(new PlannerAlert(
                    PlannerAlertKind.CalendarEvent,
                    item.Id,
                    item.Title,
                    item.Notes,
                    isSnoozedOccurrence ? item.SnoozedUntil!.Value : occurrenceStart.AddMinutes(-item.RemindBeforeMinutes),
                    occurrenceStart,
                    localNow > occurrenceStart));
            }
        }

        return result
            .OrderBy(alert => alert.Kind)
            .ThenBy(alert => alert.ScheduledAt)
            .ToList();
    }

    // Ближайшее будущее время срабатывания (строго после now) или null, если его нет.
    // Нужно планировщику, чтобы не опрашивать списки каждую секунду, а просыпаться
    // ровно к сроку; уже просроченные срабатывания здесь не интересуют — их ловит GetDueAlerts.
    public static DateTime? GetNextAlertTime(
        IReadOnlyList<ReminderItem> reminders,
        IReadOnlyList<CalendarEvent> events,
        DateTime now)
    {
        DateTime localNow = ReminderService.AsLocalWall(now);
        DateTime? next = null;

        void Consider(DateTime candidate)
        {
            DateTime localCandidate = ReminderService.AsLocalWall(candidate);
            if (localCandidate > localNow && (next is null || localCandidate < next.Value))
            {
                next = localCandidate;
            }
        }

        foreach (ReminderItem reminder in reminders)
        {
            if (reminder.IsCompleted) continue;
            Consider(reminder.EffectiveDueAt);
        }

        foreach (CalendarEvent item in events)
        {
            bool snoozedOccurrencePending = item.SnoozedOccurrenceStart is { } snoozedStart
                && item.LastAlertedOccurrenceStart != snoozedStart
                && item.SnoozedUntil is not null;
            if (snoozedOccurrencePending)
            {
                Consider(item.SnoozedUntil!.Value);
            }

            if (item.Recurrence == CalendarRecurrence.None)
            {
                if (item.LastAlertedOccurrenceStart != item.StartAt && !snoozedOccurrencePending)
                {
                    Consider(item.StartAt.AddMinutes(-item.RemindBeforeMinutes));
                }

                continue;
            }

            // У повторяющихся событий следующее вхождение после now наступает не позже
            // чем через один период, а подтверждённое — ещё через один; 70 дней с запасом
            // покрывают и месячный повтор с пропущенным вхождением.
            foreach (CalendarOccurrence occurrence in CalendarService.Expand(item, localNow, localNow.AddDays(70)))
            {
                if (item.LastAlertedOccurrenceStart == occurrence.OccurrenceStart) continue;

                bool isSnoozedOccurrence = item.SnoozedOccurrenceStart == occurrence.OccurrenceStart;
                Consider(isSnoozedOccurrence && item.SnoozedUntil is { } until
                    ? until
                    : occurrence.OccurrenceStart.AddMinutes(-item.RemindBeforeMinutes));
            }
        }

        return next;
    }
}

public static class PlannerTextFormatter
{
    public static string FormatWhen(DateTime when, DateTime now)
    {
        DateTime localWhen = ReminderService.AsLocalWall(when);
        DateTime localNow = ReminderService.AsLocalWall(now);
        string time = localWhen.ToString("HH:mm", CultureInfo.InvariantCulture);
        int dayDelta = (localWhen.Date - localNow.Date).Days;

        return dayDelta switch
        {
            0 => $"сегодня в {time}",
            1 => $"завтра в {time}",
            2 => $"послезавтра в {time}",
            -1 => $"вчера в {time}",
            >= 3 and <= 6 => $"{WeekdayPrepositional(localWhen.DayOfWeek)} в {time}",
            _ => $"{localWhen:dd.MM.yyyy} в {time}"
        };
    }

    public static string FormatWhenTitle(DateTime when, DateTime now)
    {
        string formatted = FormatWhen(when, now);
        return char.ToUpperInvariant(formatted[0]) + formatted[1..];
    }

    public static string FormatRelative(DateTime when, DateTime now)
    {
        DateTime localWhen = ReminderService.AsLocalWall(when);
        DateTime localNow = ReminderService.AsLocalWall(now);
        TimeSpan delta = localWhen - localNow;

        if (delta < TimeSpan.Zero)
        {
            TimeSpan overdue = -delta;
            return overdue < TimeSpan.FromMinutes(1)
                ? "просрочено только что"
                : $"просрочено на {FormatSpan(overdue)}";
        }

        if (delta < TimeSpan.FromMinutes(1)) return "сейчас";
        return $"через {FormatSpan(delta)}";
    }

    public static string FormatSpan(TimeSpan span)
    {
        if (span < TimeSpan.FromMinutes(1)) return "меньше минуты";

        var parts = new List<string>();
        int days = span.Days;
        int hours = span.Hours;
        int minutes = span.Minutes;

        if (days > 0) parts.Add(Plural(days, "день", "дня", "дней"));
        if (hours > 0) parts.Add(Plural(hours, "час", "часа", "часов"));
        if (minutes > 0 || parts.Count == 0) parts.Add(Plural(minutes, "минуту", "минуты", "минут"));
        return string.Join(' ', parts);
    }

    public static string FormatRemindBefore(int remindBeforeMinutes) => remindBeforeMinutes switch
    {
        0 => "в момент начала",
        5 => "за 5 минут",
        15 => "за 15 минут",
        30 => "за 30 минут",
        60 => "за 1 час",
        1440 => "за 1 день",
        _ => $"за {FormatSpan(TimeSpan.FromMinutes(remindBeforeMinutes))}"
    };

    public static string FormatOccurrenceLabel(CalendarOccurrence occurrence, DateTime now)
    {
        CalendarEvent item = occurrence.Event;
        string recurrenceNote = item.Recurrence == CalendarRecurrence.None
            ? string.Empty
            : $" · {CalendarRecurrenceInfo.GetLabel(item.Recurrence).ToLowerInvariant()}";
        return $"{FormatWhen(occurrence.OccurrenceStart, now)} — {item.Title}{recurrenceNote}";
    }

    private static string WeekdayPrepositional(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "в понедельник",
        DayOfWeek.Tuesday => "во вторник",
        DayOfWeek.Wednesday => "в среду",
        DayOfWeek.Thursday => "в четверг",
        DayOfWeek.Friday => "в пятницу",
        DayOfWeek.Saturday => "в субботу",
        DayOfWeek.Sunday => "в воскресенье",
        _ => throw new ArgumentOutOfRangeException(nameof(day), day, "Неизвестный день недели.")
    };

    private static string Plural(int value, string one, string few, string many)
    {
        int mod100 = value % 100;
        int mod10 = value % 10;
        string form = mod100 is >= 11 and <= 14
            ? many
            : mod10 switch
            {
                1 => one,
                >= 2 and <= 4 => few,
                _ => many
            };
        return $"{value} {form}";
    }
}
