using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class UninstallServiceTests
{
    private sealed class FakeElevationHelper : IElevationHelper
    {
        public bool IsCurrentProcessElevated => false;
        public List<(string ScriptPath, bool Wait)> PowerShellCalls { get; } = [];
        public List<string> ScriptContents { get; } = [];
        public string? ErrorToReturn { get; set; }

        public TaskCommandResult RunSchtasks(string arguments) => new(0, string.Empty, string.Empty);

        public bool TryRunPowerShellScript(string scriptPath, bool wait, out string? errorMessage)
        {
            PowerShellCalls.Add((scriptPath, wait));
            ScriptContents.Add(File.Exists(scriptPath) ? File.ReadAllText(scriptPath) : string.Empty);
            errorMessage = ErrorToReturn;
            return ErrorToReturn == null;
        }
    }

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
        bool defenderExclusionRemoved = false;
        bool locksReleased = false;

        try
        {
            var service = new UninstallService();
            UninstallResult result = service.ExecuteUninstall(
                restoreSystemState: () => restored = true,
                removeAutoStart: () => autoStartRemoved = true,
                removeDefenderExclusion: () => defenderExclusionRemoved = true,
                releaseLocks: () => locksReleased = true,
                appDataDir: appDataDir,
                updateTempDir: updateDir,
                tempDirectory: tempRoot,
                launchSelfDeleteScript: false);

            Assert.True(restored);
            Assert.True(autoStartRemoved);
            Assert.True(defenderExclusionRemoved);
            Assert.True(locksReleased);
            Assert.False(Directory.Exists(appDataDir));
            Assert.False(Directory.Exists(updateDir));
            Assert.True(result.FullySucceeded);
            Assert.Empty(result.Errors);
            Assert.False(result.SelfDeleteLaunched);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_CallbackThrows_RecordsErrorAndContinuesCleanup()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        string appDataDir = Path.Combine(tempRoot, "AppData");
        Directory.CreateDirectory(appDataDir);
        File.WriteAllText(Path.Combine(appDataDir, "settings.json"), "{}");

        try
        {
            var service = new UninstallService();
            UninstallResult result = service.ExecuteUninstall(
                removeAutoStart: () => throw new InvalidOperationException("schtasks недоступен"),
                appDataDir: appDataDir,
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                tempDirectory: tempRoot,
                launchSelfDeleteScript: false);

            Assert.False(result.FullySucceeded);
            Assert.Contains(result.Errors, e => e.Contains("Удаление автозапуска") && e.Contains("schtasks недоступен"));
            Assert.False(Directory.Exists(appDataDir));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_LockedAppData_RecordsErrorInsteadOfSilentPartialDelete()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        string appDataDir = Path.Combine(tempRoot, "AppData");
        Directory.CreateDirectory(appDataDir);
        string lockedFile = Path.Combine(appDataDir, "in-use.bin");
        File.WriteAllText(lockedFile, "data");

        FileStream? lockStream = null;
        try
        {
            lockStream = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            var service = new UninstallService();
            UninstallResult result = service.ExecuteUninstall(
                appDataDir: appDataDir,
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                tempDirectory: tempRoot,
                launchSelfDeleteScript: false);

            Assert.False(result.FullySucceeded);
            Assert.Contains(result.Errors, e => e.Contains("Данные приложения"));
            Assert.True(Directory.Exists(appDataDir));
        }
        finally
        {
            lockStream?.Dispose();
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_SweepsOrphanedTempScriptsAndKeepsOtherFiles()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        string orphanXml = Path.Combine(tempRoot, "capricorn-autostart-0123456789abcdef0123456789abcdef.xml");
        string orphanPs1 = Path.Combine(tempRoot, "capricorn-defender-0123456789abcdef0123456789abcdef.ps1");
        string orphanUninstall = Path.Combine(tempRoot, "capricorn-uninstall-old.ps1");
        string keepFile = Path.Combine(tempRoot, "keep.txt");
        File.WriteAllText(orphanXml, "<xml/>");
        File.WriteAllText(orphanPs1, "script");
        File.WriteAllText(orphanUninstall, "script");
        File.WriteAllText(keepFile, "keep");

        try
        {
            var service = new UninstallService();
            service.ExecuteUninstall(
                appDataDir: Path.Combine(tempRoot, "AppData"),
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                tempDirectory: tempRoot,
                launchSelfDeleteScript: false);

            Assert.False(File.Exists(orphanXml));
            Assert.False(File.Exists(orphanPs1));
            Assert.False(File.Exists(orphanUninstall));
            Assert.True(File.Exists(keepFile));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_SelfDeleteLaunchFails_RecordsErrorAndCleansUpScript()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        string appDir = Path.Combine(tempRoot, "App");
        Directory.CreateDirectory(appDir);
        File.WriteAllText(Path.Combine(appDir, "ProjectCapricorn.exe"), "exe");

        try
        {
            var elevation = new FakeElevationHelper { ErrorToReturn = "Повышение прав отменено пользователем." };
            var service = new UninstallService(elevation);

            UninstallResult result = service.ExecuteUninstall(
                appDataDir: Path.Combine(tempRoot, "AppData"),
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                appBaseDir: appDir,
                tempDirectory: tempRoot);

            Assert.False(result.SelfDeleteLaunched);
            Assert.Contains(result.Errors, e => e.Contains("Не удалось запустить удаление приложения") && e.Contains("отменено"));
            var call = Assert.Single(elevation.PowerShellCalls);
            Assert.False(File.Exists(call.ScriptPath));
            Assert.True(Directory.Exists(appDir));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_SelfDeleteLaunched_ReportsSuccessWithRetryScript()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        string appDir = Path.Combine(tempRoot, "App");
        Directory.CreateDirectory(appDir);
        File.WriteAllText(Path.Combine(appDir, "ProjectCapricorn.exe"), "exe");

        try
        {
            var elevation = new FakeElevationHelper();
            var service = new UninstallService(elevation);

            UninstallResult result = service.ExecuteUninstall(
                appDataDir: Path.Combine(tempRoot, "AppData"),
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                appBaseDir: appDir,
                tempDirectory: tempRoot);

            Assert.True(result.SelfDeleteLaunched);
            Assert.True(result.FullySucceeded);
            var call = Assert.Single(elevation.PowerShellCalls);
            Assert.False(call.Wait);
            string script = Assert.Single(elevation.ScriptContents);
            Assert.Contains("for ($attempt = 0; $attempt -lt 120", script);
            Assert.Contains("Test-Path -LiteralPath $target", script);
            Assert.Contains("Start-Sleep -Milliseconds 250", script);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ExecuteUninstall_MissingApplicationDirectory_RecordsErrorWithoutLaunchingScript()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"capri-uninstall-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var elevation = new FakeElevationHelper();
            var service = new UninstallService(elevation);

            UninstallResult result = service.ExecuteUninstall(
                appDataDir: Path.Combine(tempRoot, "AppData"),
                updateTempDir: Path.Combine(tempRoot, "UpdateTemp"),
                appBaseDir: Path.Combine(tempRoot, "MissingApp"),
                tempDirectory: tempRoot);

            Assert.False(result.SelfDeleteLaunched);
            Assert.Contains(result.Errors, e => e.Contains("Папка приложения не будет удалена автоматически"));
            Assert.Empty(elevation.PowerShellCalls);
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
