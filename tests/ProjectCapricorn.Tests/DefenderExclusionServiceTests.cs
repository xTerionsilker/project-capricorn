using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class DefenderExclusionServiceTests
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
    public void BuildAddExclusionScript_ContainsGuardAndEscapedAddMpPreference()
    {
        string script = DefenderExclusionService.BuildAddExclusionScript(@"C:\Apps\Project'Capricorn\");

        Assert.Contains("$ErrorActionPreference = 'Stop'", script);
        Assert.Contains("Get-MpPreference -ErrorAction Stop", script);
        Assert.Contains("$preferences.ExclusionPath -notcontains $folder", script);
        Assert.Contains(@"$folder = 'C:\Apps\Project''Capricorn'", script);
        Assert.Contains("Add-MpPreference -ExclusionPath $folder -ErrorAction Stop", script);
    }

    [Fact]
    public void TryAddExclusion_ExistingFolder_RunsElevatedScriptWithWaitAndCleansUp()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"capri-defender-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var elevation = new FakeElevationHelper();
            var service = new DefenderExclusionService(elevation);

            bool ok = service.TryAddExclusion(folder, out string? error);

            Assert.True(ok, error);
            var call = Assert.Single(elevation.PowerShellCalls);
            Assert.True(call.Wait);
            Assert.Contains($"$folder = '{folder}'", Assert.Single(elevation.ScriptContents));
            Assert.False(File.Exists(call.ScriptPath));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TryAddExclusion_ElevationFailure_ReturnsFalseWithError()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"capri-defender-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var elevation = new FakeElevationHelper { ErrorToReturn = "Повышение прав отменено пользователем." };
            var service = new DefenderExclusionService(elevation);

            bool ok = service.TryAddExclusion(folder, out string? error);

            Assert.False(ok);
            Assert.Equal("Повышение прав отменено пользователем.", error);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TryAddExclusion_MissingOrEmptyFolder_ReturnsFalseWithoutElevation()
    {
        var elevation = new FakeElevationHelper();
        var service = new DefenderExclusionService(elevation);
        string missing = Path.Combine(Path.GetTempPath(), $"capri-defender-missing-{Guid.NewGuid():N}");

        Assert.False(service.TryAddExclusion(missing, out string? missingError));
        Assert.False(string.IsNullOrWhiteSpace(missingError));
        Assert.False(service.TryAddExclusion("  ", out string? emptyError));
        Assert.False(string.IsNullOrWhiteSpace(emptyError));
        Assert.Empty(elevation.PowerShellCalls);
    }

    [Fact]
    public void AppFolderPath_MatchesBaseDirectoryWithoutTrailingSeparator()
    {
        string expected = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        Assert.Equal(expected, DefenderExclusionService.GetAppFolderPath());
        Assert.Equal(expected, new DefenderExclusionService(new FakeElevationHelper()).AppFolderPath);
    }
}
