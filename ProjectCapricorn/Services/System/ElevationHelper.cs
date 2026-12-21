using System.Diagnostics;
using System.Text;
using ProjectCapricorn.ElevationProtocol;

namespace ProjectCapricorn.Services;

public interface IElevationHelper
{
    bool IsCurrentProcessElevated { get; }
    TaskCommandResult RunSchtasks(string arguments);
    bool TryRunPowerShellScript(string scriptPath, bool wait, out string? errorMessage);
}

// Прямой запуск powershell-скрипта текущим (уже повышенным) процессом.
public delegate bool DirectPowerShellRunner(string scriptPath, bool wait, out string? errorMessage);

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
        string? command = ParseWindowsArguments(arguments).FirstOrDefault();
        return command is not null &&
            (command.Equals("/Create", StringComparison.OrdinalIgnoreCase)
            || command.Equals("/Delete", StringComparison.OrdinalIgnoreCase)
            || command.Equals("/Run", StringComparison.OrdinalIgnoreCase)
            || command.Equals("/End", StringComparison.OrdinalIgnoreCase));
    }

    private static IReadOnlyList<string> ParseWindowsArguments(string commandLine)
    {
        var result = new List<string>();
        var token = new StringBuilder();
        bool quoted = false;
        int slashes = 0;

        for (int i = 0; i < commandLine.Length; i++)
        {
            char current = commandLine[i];
            if (current == '\\')
            {
                slashes++;
                continue;
            }

            if (current == '"')
            {
                token.Append('\\', slashes / 2);
                if ((slashes & 1) != 0) token.Append('"');
                else quoted = !quoted;
                slashes = 0;
                continue;
            }

            token.Append('\\', slashes);
            slashes = 0;
            if (char.IsWhiteSpace(current) && !quoted)
            {
                if (token.Length > 0)
                {
                    result.Add(token.ToString());
                    token.Clear();
                }
                continue;
            }

            token.Append(current);
        }

        token.Append('\\', slashes);
        if (token.Length > 0) result.Add(token.ToString());
        return result;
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
            var startInfo = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = wait,
                RedirectStandardError = wait
            };
            if (!wait)
            {
                using var process = Process.Start(startInfo);
                if (process != null) return true;
                errorMessage = "Не удалось запустить powershell.exe.";
                return false;
            }

            var execution = ProcessExecution.Run(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }, PowerShellWaitTimeoutMs);
            if (execution.TimedOut)
            {
                errorMessage = "Таймаут выполнения скрипта PowerShell.";
                return false;
            }

            if (execution.ExitCode != 0)
            {
                errorMessage = !string.IsNullOrWhiteSpace(execution.StandardError)
                    ? execution.StandardError.Trim()
                    : !string.IsNullOrWhiteSpace(execution.StandardOutput)
                        ? execution.StandardOutput.Trim()
                        : $"Скрипт завершился с кодом {execution.ExitCode}.";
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
