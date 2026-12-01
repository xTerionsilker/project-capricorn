using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class UsbTriggerServiceTests
{
    [Fact]
    public void BuildUsbWatchScript_ContainsSerialAndExecutableWithoutDuplicateCheck()
    {
        string script = UsbTriggerService.BuildUsbWatchScript("A1B2C3D4", @"C:\Apps\My Capri\ProjectCapricorn.exe");

        Assert.Contains("$targetSerial = 'A1B2C3D4'", script);
        Assert.Contains(@"$exePath = 'C:\Apps\My Capri\ProjectCapricorn.exe'", script);
        Assert.Contains("Win32_VolumeChangeEvent", script);
        Assert.Contains("Start-Process -FilePath $exePath -WorkingDirectory $workDir -ArgumentList '--usb-trigger', $targetSerial", script);
        Assert.DoesNotContain("Get-Process", script);
    }

    [Fact]
    public void TryParseUsbTriggerArgs_ParsesFlagAndSerialVariants()
    {
        Assert.False(UsbTriggerService.TryParseUsbTriggerArgs([], out _));
        Assert.False(UsbTriggerService.TryParseUsbTriggerArgs(["--other"], out _));

        Assert.True(UsbTriggerService.TryParseUsbTriggerArgs(["--usb-trigger"], out string? noSerial));
        Assert.Null(noSerial);

        Assert.True(UsbTriggerService.TryParseUsbTriggerArgs(["--usb-trigger", "a1b2c3d4"], out string? spacedSerial));
        Assert.Equal("A1B2C3D4", spacedSerial);

        Assert.True(UsbTriggerService.TryParseUsbTriggerArgs(["--usb-trigger=ff001122"], out string? eqSerial));
        Assert.Equal("FF001122", eqSerial);
    }

    [Fact]
    public void IsTargetDrivePresent_MatchesCaseInsensitively()
    {
        var drives = new List<UsbDriveInfo>
        {
            new("E:", "KINGSTON", "A1B2C3D4", 1024)
        };
        var service = new UsbTriggerService(drivesProvider: () => drives);

        Assert.True(service.IsTargetDrivePresent("a1b2c3d4"));
        Assert.False(service.IsTargetDrivePresent("DEADBEEF"));
        Assert.False(service.IsTargetDrivePresent(null));
    }

    [Fact]
    public void BuildTaskXml_IncludesHighestRunLevelStopExistingAndScriptArgs()
    {
        string xml = UsbTriggerService.BuildTaskXml(@"C:\Data\usb-launch.ps1", @"PC\User");

        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml);
        Assert.Contains("<MultipleInstancesPolicy>StopExisting</MultipleInstancesPolicy>", xml);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml);
        Assert.Contains("<Command>powershell.exe</Command>", xml);
        Assert.Contains(@"usb-launch.ps1", xml);
    }

    [Fact]
    public void UsbDriveInfo_DisplayLabel_FormatsNameSerialAndSize()
    {
        var drive = new UsbDriveInfo("E:", "KINGSTON", "A1B2C3D4", 16L * 1024 * 1024 * 1024);

        Assert.Equal("E: — KINGSTON [A1B2C3D4] (16 ГБ)", drive.DisplayLabel);

        var unnamed = new UsbDriveInfo("F:", string.Empty, "11223344", 512L * 1024 * 1024);
        Assert.Equal("F: — USB-накопитель [11223344] (512 МБ)", unnamed.DisplayLabel);
    }

    [Fact]
    public void TryConfigure_EnableAndDisable_CreatesAndRemovesScriptAndTask()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"capricorn-usb-test-{Guid.NewGuid():N}");
        const string fakeExe = @"C:\Apps\ProjectCapricorn.exe";
        string? storedXml = null;
        var executedCommands = new List<string>();

        try
        {
            var service = CreateMockService(tempDir, fakeExe, () => storedXml, xml => storedXml = xml, executedCommands);

            Assert.False(service.IsEnabled());
            Assert.True(service.TryConfigure("a1b2c3d4", out string? enableError), enableError);
            Assert.True(service.IsEnabled());

            string scriptPath = service.GetScriptPath();
            Assert.True(File.Exists(scriptPath));
            Assert.Contains("$targetSerial = 'A1B2C3D4'", File.ReadAllText(scriptPath));
            Assert.Contains(executedCommands, c => c.StartsWith("/Create ", StringComparison.Ordinal));
            Assert.Contains(executedCommands, c => c.StartsWith("/Run ", StringComparison.Ordinal));

            Assert.True(service.TryConfigure(null, out string? disableError), disableError);
            Assert.False(service.IsEnabled());
            Assert.False(File.Exists(scriptPath));
            Assert.Contains(executedCommands, c => c.StartsWith("/Delete ", StringComparison.Ordinal));
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    [Fact]
    public void TryConfigure_MissingExecutable_ReturnsFalseWithError()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"capricorn-usb-test-{Guid.NewGuid():N}");
        var service = CreateMockService(tempDir, null, () => null, _ => { }, []);

        Assert.False(service.TryConfigure("A1B2C3D4", out string? error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    private static UsbTriggerService CreateMockService(
        string appDataDir,
        string? exePath,
        Func<string?> getXml,
        Action<string?> setXml,
        List<string> executedCommands)
    {
        return new UsbTriggerService(
            taskName: "TestCapriUsb",
            appDataDirProvider: () => appDataDir,
            executablePathProvider: () => exePath,
            fileExists: path => exePath != null && (path == exePath || File.Exists(path)),
            commandRunner: args =>
            {
                executedCommands.Add(args);
                if (args.StartsWith("/Query ", StringComparison.Ordinal))
                {
                    string? xml = getXml();
                    return xml != null
                        ? new TaskCommandResult(0, xml, string.Empty)
                        : new TaskCommandResult(1, string.Empty, "Not found");
                }
                if (args.StartsWith("/Create ", StringComparison.Ordinal))
                {
                    Match m = Regex.Match(args, "/XML \"([^\"]+)\"");
                    if (!m.Success) return new TaskCommandResult(1, string.Empty, "Missing /XML");
                    setXml(File.ReadAllText(m.Groups[1].Value));
                    return new TaskCommandResult(0, string.Empty, string.Empty);
                }
                if (args.StartsWith("/Delete ", StringComparison.Ordinal))
                {
                    setXml(null);
                    return new TaskCommandResult(0, string.Empty, string.Empty);
                }
                return new TaskCommandResult(0, string.Empty, string.Empty);
            },
            currentUserProvider: () => @"PC\User");
    }
}
