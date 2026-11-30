using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class UninstallServiceTests
{
    [Fact]
    public void ExecuteUninstall_DeletesAppDataAndTempDirsAndInvokesCallbacks()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        string appDataDir = Path.Combine(tempRoot, "AppData");
        string modelsDir = Path.Combine(appDataDir, "models");
        string updateDir = Path.Combine(tempRoot, "UpdateTemp");

        Directory.CreateDirectory(modelsDir);
        Directory.CreateDirectory(updateDir);
        File.WriteAllText(Path.Combine(appDataDir, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(modelsDir, "model.bin"), "data");
        File.WriteAllText(Path.Combine(updateDir, "update.zip"), "zip");

        bool restored = false;
        bool autoStartRemoved = false;
        bool locksReleased = false;

        try
        {
            var service = new UninstallService();
            service.ExecuteUninstall(
                restoreSystemState: () => restored = true,
                removeAutoStart: () => autoStartRemoved = true,
                releaseLocks: () => locksReleased = true,
                appDataDir: appDataDir,
                updateTempDir: updateDir,
                launchSelfDeleteScript: false);

            Assert.True(restored);
            Assert.True(autoStartRemoved);
            Assert.True(locksReleased);
            Assert.False(Directory.Exists(appDataDir));
            Assert.False(Directory.Exists(updateDir));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void CanDeleteApplicationDirectory_RejectsDriveRootAndDevFolder()
    {
        Assert.False(UninstallService.CanDeleteApplicationDirectory(Path.GetPathRoot(Environment.CurrentDirectory)));
        Assert.False(UninstallService.CanDeleteApplicationDirectory(AppContext.BaseDirectory));
        Assert.True(UninstallService.IsDevelopmentDirectory(AppContext.BaseDirectory));
    }

    [Fact]
    public void BuildSelfDeleteScript_ContainsWaitProcessAndCleanupCommands()
    {
        string script = UninstallService.BuildSelfDeleteScript(
            4242,
            @"C:\Apps\Project'Capricorn",
            @"C:\Temp\uninstall.ps1");

        Assert.Contains("Wait-Process -Id 4242", script);
        Assert.Contains(@"C:\Apps\Project''Capricorn", script);
        Assert.Contains(@"C:\Temp\uninstall.ps1", script);
    }
}
