using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class RegistryAuditServiceTests
{
    [Fact]
    public void AnalyzePathValue_ExistingQuotedExecutableWithArgs_ReturnsNull()
    {
        var issue = RegistryAuditService.AnalyzePathValue(
            @"HKEY_CURRENT_USER\Software\Test",
            "App",
            "\"C:\\Program Files\\App\\app.exe\" --minimized",
            pathExists: p => string.Equals(p, @"C:\Program Files\App\app.exe", StringComparison.OrdinalIgnoreCase));

        Assert.Null(issue);
    }

    [Fact]
    public void AnalyzePathValue_MissingFile_ReturnsBrokenPath()
    {
        var issue = RegistryAuditService.AnalyzePathValue(
            @"HKEY_CURRENT_USER\Software\Test",
            "MissingApp",
            "C:\\Missing\\app.exe --silent",
            pathExists: _ => false);

        Assert.NotNull(issue);
        Assert.Equal(RegistryIssueKind.BrokenPath, issue.Kind);
    }

    [Fact]
    public void AnalyzePathValue_UnbalancedQuotes_ReturnsAnomalousPath()
    {
        var issue = RegistryAuditService.AnalyzePathValue(
            @"HKEY_LOCAL_MACHINE\Software\Test",
            "BrokenQuote",
            "\"C:\\App\\app.exe",
            pathExists: _ => true);

        Assert.NotNull(issue);
        Assert.Equal(RegistryIssueKind.AnomalousPath, issue.Kind);
    }

    [Fact]
    public void AnalyzePathValue_UnexpandedEnvVar_ReturnsAnomalousPath()
    {
        var issue = RegistryAuditService.AnalyzePathValue(
            @"HKEY_LOCAL_MACHINE\Software\Test",
            "BadEnv",
            @"%NON_EXISTENT_VAR_XYZ%\app.exe",
            pathExists: _ => true);

        Assert.NotNull(issue);
        Assert.Equal(RegistryIssueKind.AnomalousPath, issue.Kind);
    }

    [Fact]
    public void AnalyzePathValue_TempDirectoryReference_ReturnsJunkPath()
    {
        var issue = RegistryAuditService.AnalyzePathValue(
            @"HKEY_CURRENT_USER\Software\Test",
            "TempInstaller",
            @"C:\Users\User\AppData\Local\Temp\setup.exe",
            pathExists: _ => true);

        Assert.NotNull(issue);
        Assert.Equal(RegistryIssueKind.JunkPath, issue.Kind);
    }
}