using System.Diagnostics;

namespace ProjectCapricorn.Services;

public interface IElevationHelper
{
    bool IsCurrentProcessElevated { get; }
    TaskCommandResult RunSchtasks(string arguments);
    bool TryRunPowerShellScript(string scriptPath, bool wait, out string? errorMessage);
}

// Прямой запуск powershell-скрипта текущим (уже повышенным) процессом.
public delegate bool DirectPowerShellRunner(string scriptPath, bool wait, out string? errorMessage);

internal sealed record ElevationRequest(string Operation, string? Arguments, string? ScriptPath, bool Wait);

internal sealed record ElevationResult(int ExitCode, string StandardOutput, string StandardError);

// Исполняет [ADMIN]-операции: schtasks сначала пробует напрямую и повторяет через elevated-демона
// только при неудаче изменяющих команд; powershell-скрипты обновления/удаления всегда идут через демона,
// если текущий процесс не повышен. Демон запускается лениво при первой повышенной операции (один UAC на сессию).
public sealed class ElevationHelper : IElevationHelper
{
    public const string HelperExeFileName = "CapricornAdminHelper.exe";
    internal const string OperationSchtasks = "schtasks";
    internal const string OperationPowerShell = "powershell";
    private const int PowerShellWaitTimeoutMs = 180000;

    private readonly Func<bool> _isElevatedProvider;
    private readonly TaskCommandRunner _directRunner;
    private readonly DirectPowerShellRunner _directPowerShellRunner;
    private readonly IElevatedTransport _elevatedTransport;

    public ElevationHelper(
        Func<bool>? isElevatedProvider = null,
        TaskCommandRunner? directSchtasksRunner = null,
        DirectPowerShellRunner? directPowerShellRunner = null,
        Func<string?>? helperPathProvider = null)
        : this(
            isElevatedProvider,
            new DaemonElevatedTransport(helperPathProvider),
            directSchtasksRunner,
            directPowerShellRunner)
    {
    }

    internal ElevationHelper(
        Func<bool>? isElevatedProvider,
        IElevatedTransport elevatedTransport,
        TaskCommandRunner? directSchtasksRunner = null,
        DirectPowerShellRunner? directPowerShellRunner = null)
    {
        _isElevatedProvider = isElevatedProvider ?? DefaultIsElevated;
        _elevatedTransport = elevatedTransport;
        _directRunner = directSchtasksRunner ?? TaskSchedulerHelper.RunSchtasks;
        _directPowerShellRunner = directPowerShellRunner ?? DefaultRunPowerShellDirect;
    }

    public bool IsCurrentProcessElevated => _isElevatedProvider();

    public TaskCommandResult RunSchtasks(string arguments)
    {
        if (IsCurrentProcessElevated) return _directRunner(arguments);

        TaskCommandResult direct = _directRunner(arguments);
        if (direct.ExitCode == 0) return direct;
        if (!IsMutatingSchtasksCommand(arguments)) return direct;

        var request = new ElevationRequest(OperationSchtasks, arguments, null, Wait: true);
        if (!_elevatedTransport.Execute(request, out ElevationResult? result, out string? launchError))
        {
            return new TaskCommandResult(-1, string.Empty, launchError ?? "Не удалось выполнить операцию с повышенными правами.");
        }

        return new TaskCommandResult(result!.ExitCode, result.StandardOutput, result.StandardError);
    }

    public bool TryRunPowerShellScript(string scriptPath, bool wait, out string? errorMessage)
    {
        if (IsCurrentProcessElevated)
        {
            return _directPowerShellRunner(scriptPath, wait, out errorMessage);
        }

        var request = new ElevationRequest(OperationPowerShell, null, scriptPath, wait);
        if (!_elevatedTransport.Execute(request, out ElevationResult? result, out errorMessage))
        {
            return false;
        }

        if (result != null && result.ExitCode != 0)
        {
            errorMessage = !string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardError.Trim()
                : $"Скрипт завершился с кодом {result.ExitCode}.";
            return false;
        }

        return true;
    }

    internal static bool IsMutatingSchtasksCommand(string arguments)
    {
        if (arguments.Contains("/Query", StringComparison.OrdinalIgnoreCase)) return false;
        return arguments.Contains("/Create", StringComparison.OrdinalIgnoreCase)
            || arguments.Contains("/Delete", StringComparison.OrdinalIgnoreCase)
            || arguments.Contains("/Run", StringComparison.OrdinalIgnoreCase)
            || arguments.Contains("/End", StringComparison.OrdinalIgnoreCase);
    }

    private static bool DefaultIsElevated()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(
            System.Security.Principal.WindowsBuiltInRole.Administrator);
    }

    private static bool DefaultRunPowerShellDirect(string scriptPath, bool wait, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = wait,
                RedirectStandardError = wait
            });
            if (process == null)
            {
                errorMessage = "Не удалось запустить powershell.exe.";
                return false;
            }

            if (!wait) return true;

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(PowerShellWaitTimeoutMs))
            {
                try { process.Kill(); } catch { }
                errorMessage = "Таймаут выполнения скрипта PowerShell.";
                return false;
            }

            if (process.ExitCode != 0)
            {
                errorMessage = !string.IsNullOrWhiteSpace(stderr)
                    ? stderr.Trim()
                    : !string.IsNullOrWhiteSpace(stdout)
                        ? stdout.Trim()
                        : $"Скрипт завершился с кодом {process.ExitCode}.";
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
