using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace CapricornAdminHelper;

// Протокол обмена с основным приложением (см. ElevationHelper в Project Capricorn):
// one-shot:  CapricornAdminHelper.exe <requestPath> [resultPath]
// daemon:    CapricornAdminHelper.exe --daemon <pipeName> <parentPid>
// Трубу слушает невышенное основное приложение, демон подключается клиентом;
// одна JSON-строка запроса -> одна JSON-строка результата на подключение.
// request.json:  { "Operation": "schtasks"|"powershell", "Arguments": ..., "ScriptPath": ..., "Wait": ... }
// result.json:   { "ExitCode": ..., "StandardOutput": ..., "StandardError": ... }
internal sealed record ElevationRequest(string Operation, string? Arguments, string? ScriptPath, bool Wait);

internal sealed record ElevationResult(int ExitCode, string StandardOutput, string StandardError);

internal static class Program
{
    private const int SchtasksTimeoutMs = 10000;
    private const int PowerShellWaitTimeoutMs = 180000;

    public static int Main(string[] args)
    {
        if (args.Length == 0) return 2;

        if (string.Equals(args[0], "--daemon", StringComparison.Ordinal))
        {
            if (args.Length < 3 || !int.TryParse(args[2], out int parentPid)) return 2;
            return DaemonClient.Run(args[1], parentPid);
        }

        string requestPath = args[0];
        string? resultPath = args.Length > 1 && !string.IsNullOrWhiteSpace(args[1]) ? args[1] : null;

        try
        {
            ElevationRequest request;
            try
            {
                string json = File.ReadAllText(requestPath);
                request = JsonSerializer.Deserialize<ElevationRequest>(json)
                    ?? throw new InvalidOperationException("Пустой запрос.");
            }
            catch (Exception ex)
            {
                WriteResult(resultPath, new ElevationResult(-1, string.Empty, ex.Message));
                return 1;
            }

            ElevationResult result = ExecuteRequest(request);
            WriteResult(resultPath, result);
            return 0;
        }
        finally
        {
            try { if (File.Exists(requestPath)) File.Delete(requestPath); } catch { }
        }
    }

    internal static ElevationResult ExecuteRequest(ElevationRequest request) => request.Operation switch
    {
        "schtasks" => RunSchtasks(request.Arguments ?? string.Empty),
        "powershell" => RunPowerShell(request.ScriptPath ?? string.Empty, request.Wait),
        _ => new ElevationResult(-1, string.Empty, $"Неизвестная операция: {request.Operation}"),
    };

    private static ElevationResult RunSchtasks(string arguments)
    {
        try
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
                return new ElevationResult(-1, string.Empty, "Не удалось запустить schtasks.exe");
            }

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(SchtasksTimeoutMs))
            {
                try { process.Kill(); } catch { }
                return new ElevationResult(-1, stdout, "Таймаут выполнения schtasks.exe.");
            }

            return new ElevationResult(process.ExitCode, stdout, stderr);
        }
        catch (Exception ex)
        {
            return new ElevationResult(-1, string.Empty, ex.Message);
        }
    }

    private static ElevationResult RunPowerShell(string scriptPath, bool wait)
    {
        if (string.IsNullOrWhiteSpace(scriptPath))
        {
            return new ElevationResult(-1, string.Empty, "Не задан путь к скрипту.");
        }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = wait,
                RedirectStandardError = wait
            };
            using var process = Process.Start(startInfo);
            if (process == null)
            {
                return new ElevationResult(-1, string.Empty, "Не удалось запустить powershell.exe.");
            }

            if (!wait)
            {
                // Дочерний powershell продолжает работу после выхода helper'а (скрипт сам ждёт завершения основного приложения).
                return new ElevationResult(0, string.Empty, string.Empty);
            }

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(PowerShellWaitTimeoutMs))
            {
                try { process.Kill(); } catch { }
                return new ElevationResult(-1, stdout, "Таймаут выполнения скрипта PowerShell.");
            }

            return new ElevationResult(process.ExitCode, stdout, stderr);
        }
        catch (Exception ex)
        {
            return new ElevationResult(-1, string.Empty, ex.Message);
        }
    }

    private static void WriteResult(string? resultPath, ElevationResult result)
    {
        if (string.IsNullOrWhiteSpace(resultPath)) return;
        try { File.WriteAllText(resultPath, JsonSerializer.Serialize(result)); } catch { }
    }
}

// Постоянный повышенный демон на время жизни основного приложения: подключается клиентом
// к именованной трубе, которую слушает невышенное основное приложение, выполняет запросы
// и завершается сам при завершении родителя (опрос каждые 500 мс).
internal static class DaemonClient
{
    public static int Run(string pipeName, int parentPid)
    {
        using var cts = new CancellationTokenSource();
        var watchdog = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                if (!IsProcessAlive(parentPid))
                {
                    cts.Cancel();
                    break;
                }

                try { await Task.Delay(500, cts.Token); }
                catch (OperationCanceledException) { break; }
            }
        });

        try
        {
            return RunLoopAsync(pipeName, cts.Token).GetAwaiter().GetResult();
        }
        finally
        {
            try { cts.Cancel(); } catch { }
            try { watchdog.Wait(1000); } catch { }
        }
    }

    private static async Task<int> RunLoopAsync(string pipeName, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await client.ConnectAsync(token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (IOException)
            {
                continue;
            }

            try
            {
                await HandleConnectionAsync(client, token);
            }
            catch (Exception)
            {
                // Сервер ушёл (основное приложение закрыло трубу) — подключаемся заново на следующую операцию.
            }
        }

        return 0;
    }

    private static async Task HandleConnectionAsync(PipeStream client, CancellationToken token)
    {
        using var reader = new StreamReader(client, leaveOpen: true);
        using var writer = new StreamWriter(client, leaveOpen: true) { AutoFlush = true };

        string? line = await reader.ReadLineAsync(token);
        if (string.IsNullOrWhiteSpace(line)) return;

        ElevationResult result;
        try
        {
            var request = JsonSerializer.Deserialize<ElevationRequest>(line)
                ?? throw new InvalidOperationException("Пустой запрос.");
            result = Program.ExecuteRequest(request);
        }
        catch (Exception ex)
        {
            result = new ElevationResult(-1, string.Empty, ex.Message);
        }

        await writer.WriteLineAsync(JsonSerializer.Serialize(result).AsMemory(), token);
        await writer.FlushAsync(token);
    }

    private static bool IsProcessAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }
}
