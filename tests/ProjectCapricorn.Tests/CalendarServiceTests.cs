using System.IO;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CalendarServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 5, 4, 10, 0, 0);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "capricorn-calendar-" + Guid.NewGuid().ToString("N"));
    private readonly string _file;

    public CalendarServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _file = Path.Combine(_directory, "calendar.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private CalendarService CreateService() => new(_file, () => Now);

    [Fact]
    public void GetOccurrences_DailyExpandsWithinRange()
    {
        var service = CreateService();
        service.Add("пробежка", null, new DateTime(2026, 5, 4, 8, 0, 0), null, CalendarRecurrence.Daily, 15);

        IReadOnlyList<CalendarOccurrence> occurrences = service.GetOccurrences(
            new DateTime(2026, 5, 4, 0, 0, 0), new DateTime(2026, 5, 6, 23, 59, 59));

        Assert.Equal(3, occurrences.Count);
        Assert.Equal(new DateTime(2026, 5, 4, 8, 0, 0), occurrences[0].OccurrenceStart);
        Assert.Equal(new DateTime(2026, 5, 6, 8, 0, 0), occurrences[2].OccurrenceStart);
        Assert.Equal(new DateTime(2026, 5, 4, 9, 0, 0), occurrences[0].OccurrenceEnd);
    }

    [Fact]
    public void GetOccurrences_WeeklyAndMonthlyExpand()
    {
        var service = CreateService();
        service.Add("созвон", null, new DateTime(2026, 5, 6, 14, 0, 0), new DateTime(2026, 5, 6, 15, 0, 0),
            CalendarRecurrence.Weekly, 30);
        service.Add("отчёт", null, new DateTime(2026, 1, 31, 12, 0, 0), null, CalendarRecurrence.Monthly, 60);

        IReadOnlyList<CalendarOccurrence> may = service.GetOccurrences(
            new DateTime(2026, 5, 1, 0, 0, 0), new DateTime(2026, 5, 31, 23, 59, 59));

        Assert.Equal(5, may.Count); // 4 среды + 31 мая
        Assert.All(may, occurrence => Assert.True(occurrence.OccurrenceStart >= new DateTime(2026, 5, 1)));
        Assert.Contains(may, occurrence => occurrence.Event.Title == "отчёт" && occurrence.OccurrenceStart.Day == 31);
    }

    [Fact]
    public void GetOccurrences_MonthlyClampsShortMonthsFromAnchor()
    {
        var service = CreateService();
        service.Add("отчёт", null, new DateTime(2026, 1, 31, 12, 0, 0), null, CalendarRecurrence.Monthly, 0);

        IReadOnlyList<CalendarOccurrence> occurrences = service.GetOccurrences(
            new DateTime(2026, 2, 1, 0, 0, 0), new DateTime(2026, 3, 31, 23, 59, 59));

        Assert.Equal(2, occurrences.Count);
        Assert.Equal(new DateTime(2026, 2, 28, 12, 0, 0), occurrences[0].OccurrenceStart);
        Assert.Equal(new DateTime(2026, 3, 31, 12, 0, 0), occurrences[1].OccurrenceStart);
    }

    [Fact]
    public void GetNextOccurrenceStart_FindsNextForRecurringAndPastSingleReturnsNull()
    {
        var service = CreateService();
        CalendarEvent daily = service.Add("пробежка", null, new DateTime(2026, 5, 1, 8, 0, 0), null,
            CalendarRecurrence.Daily, 15);
        CalendarEvent pastSingle = service.Add("разовое", null, new DateTime(2026, 5, 1, 8, 0, 0), null,
            CalendarRecurrence.None, 15);

        Assert.Equal(new DateTime(2026, 5, 4, 8, 0, 0), service.GetNextOccurrenceStart(daily.Id, Now.Date));
        Assert.Null(service.GetNextOccurrenceStart(pastSingle.Id, Now.Date));
        Assert.Null(service.GetNextOccurrenceStart(Guid.NewGuid(), Now.Date));
    }

    [Fact]
    public void Add_InvalidRecurrenceOrRange_Throws()
    {
        var service = CreateService();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            service.Add("событие", null, Now, null, (CalendarRecurrence)99, 15));
        Assert.Throws<ArgumentException>(() =>
            service.Add("событие", null, Now.AddHours(2), Now.AddHours(1), CalendarRecurrence.None, 15));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            service.Add("событие", null, Now, null, CalendarRecurrence.None, -1));
    }

    [Fact]
    public void Update_ResetsAlertState()
    {
        var service = CreateService();
        CalendarEvent item = service.Add("созвон", null, new DateTime(2026, 5, 5, 14, 0, 0), null,
            CalendarRecurrence.None, 15);
        service.MarkAlerted(item.Id, item.StartAt);
        service.SnoozeOccurrence(item.Id, item.StartAt, TimeSpan.FromMinutes(10));

        Assert.True(service.Update(item.Id, "созвон новый", "заметка", item.StartAt.AddDays(1), null,
            CalendarRecurrence.Weekly, 30));

        CalendarEvent updated = service.GetById(item.Id)!;
        Assert.Equal("созвон новый", updated.Title);
        Assert.Equal("заметка", updated.Notes);
        Assert.Null(updated.LastAlertedOccurrenceStart);
        Assert.Null(updated.SnoozedUntil);
    }

    [Fact]
    public void MarkAlertedAndSnoozeOccurrence_StoreOccurrenceState()
    {
        var service = CreateService();
        CalendarEvent item = service.Add("пробежка", null, new DateTime(2026, 5, 4, 8, 0, 0), null,
            CalendarRecurrence.Daily, 15);

        Assert.True(service.SnoozeOccurrence(item.Id, new DateTime(2026, 5, 4, 8, 0, 0), TimeSpan.FromMinutes(20)));
        CalendarEvent snoozed = service.GetById(item.Id)!;
        Assert.Equal(new DateTime(2026, 5, 4, 8, 0, 0), snoozed.SnoozedOccurrenceStart);
        Assert.Equal(Now.AddMinutes(20), snoozed.SnoozedUntil);

        Assert.True(service.MarkAlerted(item.Id, new DateTime(2026, 5, 4, 8, 0, 0)));
        CalendarEvent alerted = service.GetById(item.Id)!;
        Assert.Equal(new DateTime(2026, 5, 4, 8, 0, 0), alerted.LastAlertedOccurrenceStart);
        Assert.Null(alerted.SnoozedUntil);
    }

    [Fact]
    public void Persistence_ReloadsEventsAcrossInstances()
    {
        var service = CreateService();
        service.Add("созвон", "подключиться заранее", new DateTime(2026, 5, 5, 14, 0, 0), null,
            CalendarRecurrence.Weekly, 45);

        CalendarEvent reloaded = Assert.Single(CreateService().GetAll());

        Assert.Equal("созвон", reloaded.Title);
        Assert.Equal(45, reloaded.RemindBeforeMinutes);
        Assert.Equal(CalendarRecurrence.Weekly, reloaded.Recurrence);
    }

    [Fact]
    public void CorruptedFile_LoadsEmpty()
    {
        File.WriteAllText(_file, "[] горох");

        Assert.Empty(CreateService().GetAll());
    }
}
