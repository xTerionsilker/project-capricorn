using Microsoft.Win32;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class AutoStartServiceTests : IDisposable
{
    private readonly string _testKeyPath = $@"Software\ProjectCapricornTests\{Guid.NewGuid():N}";

    [Fact]
    public void TrySetEnabled_EnableAndDisable_UpdatesRegistryKeyAndIsEnabled()
    {
        const string fakeExe = @"C:\Apps\ProjectCapricorn.exe";
        var service = new AutoStartService(_testKeyPath, "TestCapri", () => fakeExe);

        Assert.False(service.IsEnabled());

        bool enableOk = service.TrySetEnabled(true, out string? enableError);
        Assert.True(enableOk, enableError);
        Assert.True(service.IsEnabled());

        bool disableOk = service.TrySetEnabled(false, out string? disableError);
        Assert.True(disableOk, disableError);
        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void TrySetEnabled_MissingExecutablePath_ReturnsFalseWithError()
    {
        var service = new AutoStartService(_testKeyPath, "TestCapri", () => null);

        bool ok = service.TrySetEnabled(true, out string? error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
        Assert.False(service.IsEnabled());
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_testKeyPath, throwOnMissingSubKey: false);
    }
}
