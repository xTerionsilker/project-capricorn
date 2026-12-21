using System.Diagnostics;

namespace ProjectCapricorn.ElevationProtocol;

public sealed record ElevationRequest(string Operation, string? Arguments, string? ScriptPath, bool Wait);

public sealed record ElevationResult(int ExitCode, string StandardOutput, string StandardError);

public sealed record ProcessExecutionResult(int ExitCode, string StandardOutput, string StandardError, bool TimedOut);

public static class ProcessExecution
{
    public static ProcessExecutionResult Run(ProcessStartInfo startInfo, int timeoutMilliseconds)
    {
        using var process = Process.Start(startInfo);
        if (process == null)
        {
            return new ProcessExecutionResult(-1, string.Empty, "Не удалось запустить процесс.", false);
        }

        Task<string>? stdoutTask = startInfo.RedirectStandardOutput
            ? process.StandardOutput.ReadToEndAsync()
            : null;
        Task<string>? stderrTask = startInfo.RedirectStandardError
            ? process.StandardError.ReadToEndAsync()
            : null;
        Task processTask = process.WaitForExitAsync();
        var waits = new List<Task> { processTask };
        if (stdoutTask != null) waits.Add(stdoutTask);
        if (stderrTask != null) waits.Add(stderrTask);

        bool timedOut;
        try
        {
            Task.WhenAll(waits).WaitAsync(TimeSpan.FromMilliseconds(timeoutMilliseconds)).GetAwaiter().GetResult();
            timedOut = false;
        }
        catch (TimeoutException)
        {
            timedOut = true;
            try { process.Kill(entireProcessTree: true); } catch { }
            try { Task.WhenAll(waits).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult(); } catch { }
        }

        return new ProcessExecutionResult(
            timedOut ? -1 : process.ExitCode,
            stdoutTask?.Status == TaskStatus.RanToCompletion ? stdoutTask.Result : string.Empty,
            timedOut
                ? "Таймаут выполнения процесса."
                : stderrTask?.Status == TaskStatus.RanToCompletion ? stderrTask.Result : string.Empty,
            timedOut);
    }
}
