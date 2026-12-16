using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class PlannerAlertsTests
{
    private static readonly DateTime Now = new(2026, 5, 4, 10, 0, 0);

    private static ReminderItem Reminder(DateTime dueAt, bool completed = false, DateTime? snoozedUntil = null) => new()
    {
        Id = Guid.NewGuid(),
        Title = "дело",
        DueAt = dueAt,
        CreatedAt = Now.AddDays(-1),
        IsCompleted = completed,
        SnoozedUntil = snoozedUntil
    };

    private static CalendarEvent Event(DateTime startAt, int remindBeforeMinutes = 15,
        CalendarRecurrence recurrence = CalendarRecurrence.None, DateTime? lastAlerted = null,
        DateTime? snoozedOccurrence = null, DateTime? snoozedUntil = null) => new()
    {
        Id = Guid.NewGuid(),
        Title = "событие",
        StartAt = startAt,
        Recurrence = recurrence,
        RemindBeforeMinutes = remindBeforeMinutes,
        CreatedAt = Now.AddDays(-1),
        LastAlertedOccurrenceStart = lastAlerted,
        SnoozedOccurrenceStart = snoozedOccurrence,
        SnoozedUntil = snoozedUntil
    };

    [Fact]
    public void GetDueAlerts_ReminderDueNowOrOverdueIncludedFutureAndCompletedExcluded()
    {
        var reminders = new[]
        {
            Reminder(Now.AddMinutes(-5)),
            Reminder(Now),
            Reminder(Now.AddMinutes(5)),
            Reminder(Now.AddMinutes(-30), completed: true),
            Reminder(Now.AddMinutes(-60), snoozedUntil: Now.AddMinutes(10))
        };

        IReadOnlyList<PlannerAlert> alerts = PlannerAlertCalculator.GetDueAlerts(reminders, [], Now);

        Assert.Equal(2, alerts.Count);
        Assert.All(alerts, alert => Assert.Equal(PlannerAlertKind.Reminder, alert.Kind));
        Assert.True(alerts[0].IsOverdue);
        Assert.False(alerts[1].IsOverdue);
    }

    [Fact]
    public void GetDueAlerts_SnoozedReminderRefiresAfterSnoozeUntil()
    {
        var reminders = new[] { Reminder(Now.AddMinutes(-30), snoozedUntil: Now.AddMinutes(-1)) };

        Assert.Single(PlannerAlertCalculator.GetDueAlerts(reminders, [], Now));
    }

    [Fact]
    public void GetDueAlerts_CalendarAlertStartsAtRemindBeforeWindow()
    {
        var upcoming = Event(Now.AddMinutes(30), remindBeforeMinutes: 15);
        var inWindow = Event(Now.AddMinutes(10), remindBeforeMinutes: 15);
        var urgent = Event(Now, remindBeforeMinutes: 0);

        IReadOnlyList<PlannerAlert> alerts = PlannerAlertCalculator.GetDueAlerts([], [upcoming, inWindow, urgent], Now);

        Assert.Equal(2, alerts.Count);
        Assert.Contains(alerts, alert => alert.ItemId == inWindow.Id);
        Assert.Contains(alerts, alert => alert.ItemId == urgent.Id);
    }

    [Fact]
    public void GetDueAlerts_AcknowledgedOccurrenceSkippedNextOccurrenceFires()
    {
        DateTime yesterdayEight = new(2026, 5, 3, 8, 0, 0);
        var item = Event(new DateTime(2026, 5, 4, 8, 0, 0), remindBeforeMinutes: 15,
            recurrence: CalendarRecurrence.Daily, lastAlerted: yesterdayEight);

        // Сегодняшнее вхождение 9 мая в окно устарело для события в 8:00 (прошло 2 часа < 24ч) — всплывает.
        IReadOnlyList<PlannerAlert> alerts = PlannerAlertCalculator.GetDueAlerts([], [item], Now);

        PlannerAlert alert = Assert.Single(alerts);
        Assert.Equal(new DateTime(2026, 5, 4, 8, 0, 0), alert.OccurrenceStart);
    }

    [Fact]
    public void GetDueAlerts_MissedEventWithinGraceFiresOlderSkipped()
    {
        var recentMissed = Event(Now.AddHours(-3), remindBeforeMinutes: 15);
        var oldMissed = Event(Now.AddDays(-2).AddHours(-1), remindBeforeMinutes: 15);

        IReadOnlyList<PlannerAlert> alerts = PlannerAlertCalculator.GetDueAlerts([], [recentMissed, oldMissed], Now);

        PlannerAlert alert = Assert.Single(alerts);
        Assert.Equal(recentMissed.Id, alert.ItemId);
        Assert.True(alert.IsOverdue);
    }

    [Fact]
    public void GetDueAlerts_SnoozedCalendarOccurrenceWaitsForSnoozeUntil()
    {
        DateTime start = new(2026, 5, 4, 8, 0, 0);
        var waiting = Event(start, remindBeforeMinutes: 15, snoozedOccurrence: start, snoozedUntil: Now.AddMinutes(10));
        var refiring = Event(start, remindBeforeMinutes: 15, snoozedOccurrence: start, snoozedUntil: Now.AddMinutes(-1));

        Assert.Empty(PlannerAlertCalculator.GetDueAlerts([], [waiting], Now));
        Assert.Single(PlannerAlertCalculator.GetDueAlerts([], [refiring], Now));
    }

    [Fact]
    public void GetDueAlerts_RemindersComeBeforeCalendarEvents()
    {
        var reminders = new[] { Reminder(Now.AddMinutes(-1)) };
        var events = new[] { Event(Now.AddMinutes(-1), remindBeforeMinutes: 0) };

        IReadOnlyList<PlannerAlert> alerts = PlannerAlertCalculator.GetDueAlerts(reminders, events, Now);

        Assert.Equal(PlannerAlertKind.Reminder, alerts[0].Kind);
        Assert.Equal(PlannerAlertKind.CalendarEvent, alerts[1].Kind);
    }

    [Fact]
    public void GetNextAlertTime_NearestFutureReminderWinsOverdueAndCompletedIgnored()
    {
        var reminders = new[]
        {
            Reminder(Now.AddMinutes(30)),
            Reminder(Now.AddMinutes(10)),
            Reminder(Now.AddMinutes(-5)),
            Reminder(Now.AddMinutes(5), completed: true),
            Reminder(Now.AddMinutes(-60), snoozedUntil: Now.AddMinutes(20))
        };

        Assert.Equal(Now.AddMinutes(10), PlannerAlertCalculator.GetNextAlertTime(reminders, [], Now));
    }

    [Fact]
    public void GetNextAlertTime_CalendarUsesRemindBeforeWindow()
    {
        var upcoming = Event(Now.AddMinutes(30), remindBeforeMinutes: 15);
        var farAway = Event(Now.AddYears(2), remindBeforeMinutes: 15);

        Assert.Equal(Now.AddMinutes(15), PlannerAlertCalculator.GetNextAlertTime([], [upcoming, farAway], Now));
    }

    [Fact]
    public void GetNextAlertTime_AlreadyDueWindowIsSkipped()
    {
        // Событие уже внутри окна напоминания — оно due сейчас и в «следующее» не попадает.
        var inWindow = Event(Now.AddMinutes(10), remindBeforeMinutes: 15);

        Assert.Null(PlannerAlertCalculator.GetNextAlertTime([], [inWindow], Now));
    }

    [Fact]
    public void GetNextAlertTime_SnoozedCalendarOccurrenceUsesSnoozeUntil()
    {
        DateTime start = Now.AddMinutes(-30);
        var item = Event(start, remindBeforeMinutes: 15, snoozedOccurrence: start, snoozedUntil: Now.AddMinutes(10));

        Assert.Equal(Now.AddMinutes(10), PlannerAlertCalculator.GetNextAlertTime([], [item], Now));
    }

    [Fact]
    public void GetNextAlertTime_AcknowledgedDailyOccurrenceSkipsToTommorow()
    {
        var item = Event(new DateTime(2026, 5, 4, 8, 0, 0), remindBeforeMinutes: 15,
            recurrence: CalendarRecurrence.Daily, lastAlerted: new DateTime(2026, 5, 3, 8, 0, 0));

        Assert.Equal(new DateTime(2026, 5, 5, 7, 45, 0), PlannerAlertCalculator.GetNextAlertTime([], [item], Now));
    }

    [Fact]
    public void GetNextAlertTime_NoFutureAlerts_ReturnsNull()
    {
        Assert.Null(PlannerAlertCalculator.GetNextAlertTime([], [], Now));
        Assert.Null(PlannerAlertCalculator.GetNextAlertTime([Reminder(Now.AddMinutes(-1))], [], Now));
    }

    [Theory]
    [InlineData("2026-05-04 18:30", "сегодня в 18:30")]
    [InlineData("2026-05-05 09:00", "завтра в 09:00")]
    [InlineData("2026-05-06 09:00", "послезавтра в 09:00")]
    [InlineData("2026-05-09 09:00", "в субботу в 09:00")]
    [InlineData("2026-06-01 09:00", "01.06.2026 в 09:00")]
    [InlineData("2026-05-03 09:00", "вчера в 09:00")]
    public void FormatWhen_FormatsRussianLabels(string whenText, string expected)
    {
        DateTime when = DateTime.ParseExact(whenText, "yyyy-MM-dd HH:mm", null);
        Assert.Equal(expected, PlannerTextFormatter.FormatWhen(when, Now));
    }

    [Theory]
    [InlineData(1, "через 1 минуту")]
    [InlineData(2, "через 2 минуты")]
    [InlineData(10, "через 10 минут")]
    [InlineData(61, "через 1 час 1 минуту")]
    [InlineData(125, "через 2 часа 5 минут")]
    [InlineData(1500, "через 1 день 1 час")]
    public void FormatRelative_FutureUsesPluralForms(int minutesAhead, string expected)
    {
        Assert.Equal(expected, PlannerTextFormatter.FormatRelative(Now.AddMinutes(minutesAhead), Now));
    }

    [Fact]
    public void FormatRelative_OverdueUsesPluralForms()
    {
        Assert.Equal("просрочено на 5 минут", PlannerTextFormatter.FormatRelative(Now.AddMinutes(-5), Now));
        Assert.Equal("просрочено на 1 час", PlannerTextFormatter.FormatRelative(Now.AddHours(-1), Now));
    }

    [Fact]
    public void CapriPhrases_PlannerPools_HaveTenNonEmptyVariants()
    {
        string[][] pools =
        [
            CapriPhrases.ReminderCreatedPhrases,
            CapriPhrases.ReminderDeletedPhrases,
            CapriPhrases.ReminderCompletedPhrases,
            CapriPhrases.ReminderRescheduledPhrases,
            CapriPhrases.ReminderSnoozedPhrases,
            CapriPhrases.ReminderFiredPhrases,
            CapriPhrases.CalendarCreatedPhrases,
            CapriPhrases.CalendarDeletedPhrases,
            CapriPhrases.CalendarFiredPhrases,
            CapriPhrases.PlannerNoTimePhrases,
            CapriPhrases.PlannerEmptyTitlePhrases,
            CapriPhrases.PlannerNonePhrases
        ];

        foreach (string[] pool in pools)
        {
            Assert.Equal(10, pool.Length);
            Assert.All(pool, phrase => Assert.False(string.IsNullOrWhiteSpace(phrase)));
        }
    }
}
