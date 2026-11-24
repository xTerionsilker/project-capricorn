using ProjectCapricorn.Models;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SettingsTests
{
    [Fact]
    public void AppSettings_DefaultIdleTimeout_IsFiveSeconds()
    {
        var settings = new AppSettings();
        Assert.Equal(5, settings.IdleTimeoutSeconds);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public void SettingsWindow_AllowedTimeouts_ContainsExpectedValues(int timeout)
    {
        Assert.Contains(timeout, SettingsWindow.AllowedTimeouts);
    }
}
