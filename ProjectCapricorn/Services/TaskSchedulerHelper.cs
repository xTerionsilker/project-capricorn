using System.Diagnostics;

namespace ProjectCapricorn.Services;

public sealed record TaskCommandResult(int ExitCode, string StandardOutput, string StandardError);

public delegate TaskCommandResult TaskCommandRunner(string arguments);

/// <summary>
/// Общие утилиты запуска schtasks.exe и форматирования ошибок Планировщика заданий Windows.
/// </summary>
internal static class TaskSchedulerHelper
{
    public static TaskCommandResult RunSchtasks(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        });
        if (process == null)
        {
            return new TaskCommandResult(-1, string.Empty, "Не удалось запустить schtasks.exe");
        }

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit(10000);
        return new TaskCommandResult(process.ExitCode, stdout, stderr);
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
