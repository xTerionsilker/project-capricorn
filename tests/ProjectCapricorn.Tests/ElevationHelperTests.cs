using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ElevationHelperTests
{
    [Theory]
    [InlineData("/Query /TN \"X\" /XML", false)]
    [InlineData("/Create /TN \"X\" /XML \"C:\\t.xml\" /F", true)]
    [InlineData("/Delete /TN \"X\" /F", true)]
    [InlineData("/Run /TN \"X\"", true)]
    [InlineData("/End /TN \"X\"", true)]
    public void IsMutatingSchtasksCommand_ClassifiesCommands(string arguments, bool expected)
    {
        Assert.Equal(expected, ElevationHelper.IsMutatingSchtasksCommand(arguments));
    }

    [Fact]
    public void RunSchtasks_Elevated_UsesDirectRunnerOnly()
    {
        var transport = new FakeElevatedTransport();
        int directCalls = 0;
        var helper = new ElevationHelper(
            isElevatedProvider: () => true,
            elevatedTransport: transport,
            directSchtasksRunner: _ =>
            {
                directCalls++;
                return new TaskCommandResult(0, "ok", string.Empty);
            });

        TaskCommandResult result = helper.RunSchtasks("/Create /TN \"X\" /F");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(1, directCalls);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public void RunSchtasks_NonElevatedQueryFailure_DoesNotRetryElevated()
    {
        var transport = new FakeElevatedTransport();
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport,
            directSchtasksRunner: _ => new TaskCommandResult(1, string.Empty, "The system cannot find the file specified."));

        TaskCommandResult result = helper.RunSchtasks("/Query /TN \"Missing\" /XML");

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public void RunSchtasks_NonElevatedCreateSuccess_DoesNotUseTransport()
    {
        var transport = new FakeElevatedTransport();
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport,
            directSchtasksRunner: _ => new TaskCommandResult(0, "SUCCESS", string.Empty));

        TaskCommandResult result = helper.RunSchtasks("/Create /TN \"X\" /F");

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public void RunSchtasks_NonElevatedCreateFailure_RetriesElevatedAndReturnsTransportResult()
    {
        var transport = new FakeElevatedTransport
        {
            ResultToReturn = new ElevationResult(0, "SUCCESS", string.Empty)
        };
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport,
            directSchtasksRunner: _ => new TaskCommandResult(1, string.Empty, "ERROR: Access is denied."));

        TaskCommandResult result = helper.RunSchtasks("/Create /TN \"ProjectCapricorn\" /XML \"C:\\Temp\\task.xml\" /F");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("SUCCESS", result.StandardOutput);
        var request = Assert.Single(transport.Requests);
        Assert.Equal(ElevationHelper.OperationSchtasks, request.Operation);
        Assert.Contains("/Create", request.Arguments ?? string.Empty);
    }

    [Fact]
    public void RunSchtasks_UserDeclinesUac_ReturnsErrorResultWithoutElevating()
    {
        var transport = new FakeElevatedTransport { FailureError = "Повышение прав отменено пользователем." };
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport,
            directSchtasksRunner: _ => new TaskCommandResult(1, string.Empty, "ERROR: Access is denied."));

        TaskCommandResult result = helper.RunSchtasks("/Delete /TN \"ProjectCapricorn\" /F");

        Assert.Equal(-1, result.ExitCode);
        Assert.Equal("Повышение прав отменено пользователем.", result.StandardError);
        Assert.Single(transport.Requests);
    }

    [Fact]
    public void DaemonTransport_HelperMissing_ReturnsNotFoundError()
    {
        using var transport = new DaemonElevatedTransport(helperPathProvider: () => null);
        var request = new ElevationRequest(ElevationHelper.OperationSchtasks, "/Create /TN \"X\" /F", null, true);

        bool ok = transport.Execute(request, out _, out string? error);

        Assert.False(ok);
        Assert.Contains("не найден", error ?? string.Empty);
    }

    [Fact]
    public void DaemonTransport_UserDeclinesUac_ReturnsDeclineError()
    {
        using var transport = new DaemonElevatedTransport(
            helperPathProvider: () => typeof(ElevationHelperTests).Assembly.Location,
            daemonStarter: (string helperPath, string pipeName, int parentPid, out Process? proc, out string? error) =>
            {
                _ = helperPath;
                _ = pipeName;
                _ = parentPid;
                proc = null;
                error = "Повышение прав отменено пользователем.";
                return false;
            });
        var request = new ElevationRequest(ElevationHelper.OperationSchtasks, "/Create /TN \"X\" /F", null, true);

        bool ok = transport.Execute(request, out _, out string? error);

        Assert.False(ok);
        Assert.Equal("Повышение прав отменено пользователем.", error);
    }

    [Fact]
    public void TryRunPowerShellScript_Elevated_UsesDirectRunnerOnly()
    {
        var transport = new FakeElevatedTransport();
        string? directScript = null;
        bool directWait = true;
        var helper = new ElevationHelper(
            isElevatedProvider: () => true,
            elevatedTransport: transport,
            directPowerShellRunner: (string scriptPath, bool wait, out string? error) =>
            {
                directScript = scriptPath;
                directWait = wait;
                error = null;
                return true;
            });

        bool ok = helper.TryRunPowerShellScript(@"C:\Temp\apply_update.ps1", wait: false, out string? error);

        Assert.True(ok, error);
        Assert.Equal(@"C:\Temp\apply_update.ps1", directScript);
        Assert.False(directWait);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public void TryRunPowerShellScript_NonElevated_UsesTransportWithoutWaiting()
    {
        var transport = new FakeElevatedTransport();
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport);

        bool ok = helper.TryRunPowerShellScript(@"C:\Temp\apply_update.ps1", wait: false, out string? error);

        Assert.True(ok, error);
        var request = Assert.Single(transport.Requests);
        Assert.Equal(ElevationHelper.OperationPowerShell, request.Operation);
        Assert.Equal(@"C:\Temp\apply_update.ps1", request.ScriptPath);
        Assert.False(request.Wait);
    }

    [Fact]
    public void TryRunPowerShellScript_UserDeclinesUac_ReturnsFalseWithError()
    {
        var transport = new FakeElevatedTransport { FailureError = "Повышение прав отменено пользователем." };
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport);

        bool ok = helper.TryRunPowerShellScript(@"C:\Temp\apply_update.ps1", wait: false, out string? error);

        Assert.False(ok);
        Assert.Equal("Повышение прав отменено пользователем.", error);
    }

    [Fact]
    public void TryRunPowerShellScript_ScriptFailure_ReturnsFalseWithStderr()
    {
        var transport = new FakeElevatedTransport
        {
            ResultToReturn = new ElevationResult(-1, string.Empty, "boom")
        };
        var helper = new ElevationHelper(
            isElevatedProvider: () => false,
            elevatedTransport: transport);

        bool ok = helper.TryRunPowerShellScript(@"C:\Temp\apply_update.ps1", wait: false, out string? error);

        Assert.False(ok);
        Assert.Equal("boom", error);
    }

    [Fact]
    public void RequestAndResultJson_RoundTrip()
    {
        var request = new ElevationRequest(ElevationHelper.OperationSchtasks, "/Create /TN \"X\" /F", null, true);
        string requestJson = JsonSerializer.Serialize(request);
        var parsedRequest = JsonSerializer.Deserialize<ElevationRequest>(requestJson);
        Assert.Equal(request, parsedRequest);

        var result = new ElevationResult(3, "out", "err");
        var parsedResult = JsonSerializer.Deserialize<ElevationResult>(JsonSerializer.Serialize(result));
        Assert.Equal(result, parsedResult);
    }

    [Fact]
    public void AutoStartService_DefaultRunnerUsesElevationHelper()
    {
        const string fakeExe = @"C:\Apps\ProjectCapricorn.exe";
        string? storedXml = null;
        var elevation = new FakeElevationHelper(args =>
        {
            if (args.StartsWith("/Query ", StringComparison.Ordinal))
            {
                return storedXml != null
                    ? new TaskCommandResult(0, storedXml, string.Empty)
                    : new TaskCommandResult(1, string.Empty, "Not found");
            }
            if (args.StartsWith("/Create ", StringComparison.Ordinal))
            {
                var match = Regex.Match(args, "/XML \"(?<path>[^\"]+)\"");
                if (match.Success) storedXml = File.ReadAllText(match.Groups["path"].Value);
                return new TaskCommandResult(0, "SUCCESS", string.Empty);
            }
            if (args.StartsWith("/Delete ", StringComparison.Ordinal))
            {
                storedXml = null;
                return new TaskCommandResult(0, "SUCCESS", string.Empty);
            }
            return new TaskCommandResult(1, string.Empty, "Unknown command");
        });

        var service = new AutoStartService(
            taskName: "TestCapriElevated",
            executablePathProvider: () => fakeExe,
            fileExists: _ => true,
            currentUserProvider: () => @"PC\User",
            elevationHelper: elevation);

        Assert.True(service.TrySetEnabled(true, out string? enableError), enableError);
        Assert.True(service.IsEnabled());
        Assert.True(service.TrySetEnabled(false, out string? disableError), disableError);
        Assert.False(service.IsEnabled());
        Assert.True(elevation.SchtasksCallCount > 0);
    }

    private sealed class FakeElevatedTransport : IElevatedTransport
    {
        public List<ElevationRequest> Requests { get; } = [];
        public ElevationResult? ResultToReturn = new(0, string.Empty, string.Empty);
        public string? FailureError;

        public bool Execute(ElevationRequest request, out ElevationResult? result, out string? errorMessage)
        {
            Requests.Add(request);
            if (FailureError != null)
            {
                result = null;
                errorMessage = FailureError;
                return false;
            }

            result = ResultToReturn;
            errorMessage = null;
            return true;
        }
    }

    private sealed class FakeElevationHelper : IElevationHelper
    {
        private readonly TaskCommandRunner _runner;

        public FakeElevationHelper(TaskCommandRunner runner) => _runner = runner;

        public int SchtasksCallCount { get; private set; }

        public bool IsCurrentProcessElevated => false;

        public TaskCommandResult RunSchtasks(string arguments)
        {
            SchtasksCallCount++;
            return _runner(arguments);
        }

        public bool TryRunPowerShellScript(string scriptPath, bool wait, out string? errorMessage)
        {
            errorMessage = null;
            return true;
        }
    }
}
