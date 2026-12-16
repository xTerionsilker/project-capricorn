using System.IO;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ReminderServiceTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 5, 4, 10, 0, 0);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "capricorn-reminders-" + Guid.NewGuid().ToString("N"));
    private readonly string _file;

    public ReminderServiceTests()
    {
        Directory.CreateDirectory(_directory);
        _file = Path.Combine(_directory, "reminders.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    private ReminderService CreateService() => new(_file, () => Now);

    [Fact]
    public void Add_SortsUpcomingByEffectiveDueAndPersistsAcrossInstances()
    {
        var service = CreateService();
        service.Add("позже", Now.AddHours(2));
        service.Add("раньше", Now.AddMinutes(30));

        var reloaded = CreateService();
        IReadOnlyList<ReminderItem> items = reloaded.GetAll();

        Assert.Equal(2, items.Count);
        Assert.Equal("раньше", items[0].Title);
        Assert.Equal("позже", items[1].Title);
    }

    [Fact]
    public void Add_EmptyTitle_Throws()
    {
        var service = CreateService();
        Assert.Throws<ArgumentException>(() => service.Add("  ", Now.AddHours(1)));
    }

    [Fact]
    public void Complete_HidesFromUpcomingAndKeepsInAll()
    {
        var service = CreateService();
        ReminderItem item = service.Add("дело", Now.AddHours(1));

        Assert.True(service.Complete(item.Id));
        Assert.Empty(service.GetAll());
        Assert.Single(service.GetAll(includeCompleted: true));
        Assert.False(service.Complete(item.Id));
    }

    [Fact]
    public void Snooze_ShiftsEffectiveDueAndUpdateClearsSnooze()
    {
        var service = CreateService();
        ReminderItem item = service.Add("дело", Now.AddMinutes(5));

        Assert.True(service.Snooze(item.Id, TimeSpan.FromMinutes(10)));
        ReminderItem snoozed = service.GetById(item.Id)!;
        Assert.Equal(Now.AddMinutes(10), snoozed.EffectiveDueAt);

        Assert.True(service.Update(item.Id, "дело новое", Now.AddHours(3)));
        ReminderItem updated = service.GetById(item.Id)!;
        Assert.Equal("дело новое", updated.Title);
        Assert.Null(updated.SnoozedUntil);
        Assert.Equal(Now.AddHours(3), updated.EffectiveDueAt);
    }

    [Fact]
    public void MarkFired_IncrementsFireCountAndStampsTime()
    {
        var service = CreateService();
        ReminderItem item = service.Add("дело", Now);

        Assert.True(service.MarkFired(item.Id));
        Assert.True(service.MarkFired(item.Id));

        ReminderItem fired = service.GetById(item.Id)!;
        Assert.Equal(2, fired.FireCount);
        Assert.Equal(Now, fired.LastFiredAt);
    }

    [Fact]
    public void Delete_RemovesItemAndSecondDeleteReturnsFalse()
    {
        var service = CreateService();
        ReminderItem item = service.Add("дело", Now.AddHours(1));

        Assert.True(service.Delete(item.Id));
        Assert.False(service.Delete(item.Id));
        Assert.Empty(service.GetAll(includeCompleted: true));
    }

    [Fact]
    public void Changed_RaisedOnMutationsOnly()
    {
        var service = CreateService();
        int raised = 0;
        service.Changed += () => raised++;

        ReminderItem item = service.Add("дело", Now.AddHours(1));
        service.Complete(Guid.NewGuid());
        service.Complete(item.Id);

        Assert.Equal(2, raised);
    }

    [Fact]
    public void CorruptedFile_LoadsEmptyAndRewritesValidJson()
    {
        File.WriteAllText(_file, "{ это не json");

        var service = CreateService();

        Assert.Empty(service.GetAll(includeCompleted: true));
        var reloaded = CreateService();
        Assert.Empty(reloaded.GetAll(includeCompleted: true));
    }

    [Fact]
    public void GetAll_ReturnsClonesThatCannotMutateStore()
    {
        var service = CreateService();
        service.Add("оригинал", Now.AddHours(1));

        IReadOnlyList<ReminderItem> snapshot = service.GetAll();
        snapshot[0].Title = "подделка";
        snapshot[0].IsCompleted = true;

        Assert.Equal("оригинал", service.GetAll()[0].Title);
        Assert.Single(service.GetAll());
    }
}
