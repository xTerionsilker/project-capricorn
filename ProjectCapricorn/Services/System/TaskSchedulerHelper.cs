using System.Diagnostics;
using ProjectCapricorn.ElevationProtocol;

namespace ProjectCapricorn.Services;

public sealed record TaskCommandResult(int ExitCode, string StandardOutput, string StandardError);

public delegate TaskCommandResult TaskCommandRunner(string arguments);

internal static class TaskSchedulerHelper
{
    public static TaskCommandResult RunSchtasks(string arguments)
    {
        var result = ProcessExecution.Run(new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        }, 10000);
        return new TaskCommandResult(result.ExitCode, result.StandardOutput,
            result.TimedOut ? "Таймаут выполнения schtasks.exe." : result.StandardError);
    }

    public static string FormatCommandError(string prefix, TaskCommandResult result)
    {
        string details = !string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardError.Trim()
            : result.StandardOutput.Trim();
        return string.IsNullOrWhiteSpace(details)
            ? $"{prefix} (код {result.ExitCode})"
            : $"{prefix} {details}";
    }
}
