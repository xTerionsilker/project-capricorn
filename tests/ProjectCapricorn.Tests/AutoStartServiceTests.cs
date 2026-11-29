using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class AutoStartServiceTests : IDisposable
{
    private readonly string _testKeyPath = $@"Software\ProjectCapricornTests\{Guid.NewGuid():N}";

    [Fact]
    public void BuildTaskXml_IncludesHighestRunLevelNoBatteryKillAndNoTimeout()
    {
        string xml = AutoStartService.BuildTaskXml(@"C:\Apps\My Capri\ProjectCapricorn.exe", @"PC\User");

        Assert.Contains("<RunLevel>HighestAvailable</RunLevel>", xml);
        Assert.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", xml);
        Assert.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", xml);
        Assert.Contains("<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>", xml);
        Assert.Contains("<Delay>PT3S</Delay>", xml);
        Assert.Contains(@"<WorkingDirectory>C:\Apps\My Capri</WorkingDirectory>", xml);
        Assert.True(AutoStartService.IsTaskXmlEnabledForPath(xml, @"C:\Apps\My Capri\ProjectCapricorn.exe"));
    }

    [Fact]
    public void IsTaskXmlEnabledForPath_HandlesDisabledAndMovedExecutable()
    {
        string xml = AutoStartService.BuildTaskXml(@"C:\Apps\Capri\ProjectCapricorn.exe", @"PC\User");
        string disabledXml = xml.Replace("<Enabled>true</Enabled>", "<Enabled>false</Enabled>");

        Assert.False(AutoStartService.IsTaskXmlEnabledForPath(disabledXml, @"C:\Apps\Capri\ProjectCapricorn.exe"));
        Assert.False(AutoStartService.IsTaskXmlEnabledForPath(xml, @"D:\Other\ProjectCapricorn.exe"));
    }

    [Fact]
    public void TrySetEnabled_EnableAndDisable_ManagesTaskAndCleansLegacyRegistry()
    {
        const string fakeExe = @"C:\Apps\ProjectCapricorn.exe";
        string? storedXml = null;
        using (var key = Registry.CurrentUser.CreateSubKey(_testKeyPath, writable: true))
        {
            key.SetValue("TestCapri", $"\"{fakeExe}\"");
        }

        var service = CreateMockService(fakeExe, () => storedXml, xml => storedXml = xml);

        Assert.False(service.IsEnabled());
        Assert.True(service.TrySetEnabled(true, out string? enableError), enableError);
        Assert.True(service.IsEnabled());

        using (var key = Registry.CurrentUser.OpenSubKey(_testKeyPath, writable: false))
        {
            Assert.Null(key?.GetValue("TestCapri"));
        }

        Assert.True(service.TrySetEnabled(false, out string? disableError), disableError);
        Assert.False(service.IsEnabled());
    }


    [Fact]
    public void TrySetEnabled_MissingOrNonExistentExecutable_ReturnsFalseWithError()
    {
        var nullPathService = CreateMockService(null, () => null, _ => { });
        Assert.False(nullPathService.TrySetEnabled(true, out string? nullErr));
        Assert.False(string.IsNullOrWhiteSpace(nullErr));

        var missingFileService = new AutoStartService(
            taskName: "TestCapri",
            legacyRegistryKeyPath: _testKeyPath,
            legacyRegistryValueName: "TestCapri",
            executablePathProvider: () => @"C:\Missing\ProjectCapricorn.exe",
            fileExists: _ => false,
            commandRunner: _ => new TaskCommandResult(0, string.Empty, string.Empty),
            currentUserProvider: () => @"PC\User");

        Assert.False(missingFileService.TrySetEnabled(true, out string? missingErr));
        Assert.False(string.IsNullOrWhiteSpace(missingErr));
    }

    [Fact]
    public void MigrateLegacyRegistryIfNeeded_MigratesAndRemovesRegistryValue()
    {
        const string fakeExe = @"C:\Apps\ProjectCapricorn.exe";
        string? storedXml = null;
        using (var key = Registry.CurrentUser.CreateSubKey(_testKeyPath, writable: true))
        {
            key.SetValue("TestCapri", $"\"{fakeExe}\"");
        }

        var service = CreateMockService(fakeExe, () => storedXml, xml => storedXml = xml);

        Assert.True(service.MigrateLegacyRegistryIfNeeded());
        Assert.True(service.IsEnabled());
        Assert.False(service.MigrateLegacyRegistryIfNeeded());

        using var checkKey = Registry.CurrentUser.OpenSubKey(_testKeyPath, writable: false);
        Assert.Null(checkKey?.GetValue("TestCapri"));
    }

    private AutoStartService CreateMockService(string? exePath, Func<string?> getXml, Action<string?> setXml)
    {
        return new AutoStartService(
            taskName: "TestCapri",
            legacyRegistryKeyPath: _testKeyPath,
            legacyRegistryValueName: "TestCapri",
            executablePathProvider: () => exePath,
            fileExists: _ => exePath != null,
            commandRunner: args =>
            {
                if (args.StartsWith("/Query ", StringComparison.Ordinal))
                {
                    string? xml = getXml();
                    return xml != null
                        ? new TaskCommandResult(0, xml, string.Empty)
                        : new TaskCommandResult(1, string.Empty, "Not found");
                }
                if (args.StartsWith("/Create ", StringComparison.Ordinal))
                {
                    var match = Regex.Match(args, "/XML \"(?<path>[^\"]+)\"");
                    if (match.Success) setXml(File.ReadAllText(match.Groups["path"].Value));
                    return new TaskCommandResult(0, "SUCCESS", string.Empty);
                }
                if (args.StartsWith("/Delete ", StringComparison.Ordinal))
                {
                    setXml(null);
                    return new TaskCommandResult(0, "SUCCESS", string.Empty);
                }
                return new TaskCommandResult(1, string.Empty, "Unknown command");
            },
            currentUserProvider: () => @"PC\User");
    }

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_testKeyPath, throwOnMissingSubKey: false);
    }
}