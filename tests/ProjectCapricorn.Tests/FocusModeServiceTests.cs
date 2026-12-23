using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Tests;

public class FocusModeServiceTests
{
    private sealed class FakeSettingsService : ISettingsService
    {
        public AppSettings Current { get; set; } = new();
        public int SaveCount { get; private set; }

        public Task FlushAsync() => Task.CompletedTask;

        public AppSettings Load() => Current;

        public void Save(AppSettings settings)
        {
            Current = settings;
            SaveCount++;
        }

        public AppSettings Reset()
        {
            Current = new AppSettings();
            return Current;
        }
    }

    [Fact]
    public void Constructor_LoadsEnabledFlagFromSettings()
    {
        var settings = new FakeSettingsService { Current = new AppSettings { FocusModeEnabled = true } };

        var service = new FocusModeService(settings);

        Assert.True(service.IsEnabled);
    }

    [Fact]
    public void Toggle_SavesFlagAndRaisesStateChanged()
    {
        var settings = new FakeSettingsService();
        var service = new FocusModeService(settings);
        bool? raised = null;
        service.StateChanged += enabled => raised = enabled;

        bool result = service.Toggle();

        Assert.True(result);
        Assert.True(service.IsEnabled);
        Assert.True(settings.Current.FocusModeEnabled);
        Assert.Equal(1, settings.SaveCount);
        Assert.True(raised);
    }

    [Fact]
    public void SetEnabled_SameValue_DoesNotSaveOrRaise()
    {
        var settings = new FakeSettingsService();
        var service = new FocusModeService(settings);
        int raised = 0;
        service.StateChanged += _ => raised++;

        service.SetEnabled(false);

        Assert.Equal(0, settings.SaveCount);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void SyncFromSettings_RaisesStateChangedWithoutSaving()
    {
        var settings = new FakeSettingsService();
        var service = new FocusModeService(settings);
        int raised = 0;
        service.StateChanged += _ => raised++;

        service.SyncFromSettings(true);

        Assert.True(service.IsEnabled);
        Assert.Equal(1, raised);
        Assert.Equal(0, settings.SaveCount);
        Assert.False(settings.Current.FocusModeEnabled);
    }
}
