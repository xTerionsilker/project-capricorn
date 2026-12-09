using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;

namespace ProjectCapricorn.Services;

// Транспорт повышенных операций к демону CapricornAdminHelper.
internal interface IElevatedTransport
{
    bool Execute(ElevationRequest request, out ElevationResult? result, out string? errorMessage);
}

// Запуск процесса демона helper'а. Продакшн-реализация — Verb=runas (UAC один раз на сессию).
internal delegate bool DaemonProcessStarter(
    string helperExePath,
    string pipeName,
    int parentPid,
    out Process? process,
    out string? errorMessage);

// Ленивый демон на время жизни приложения: стартует при первой операции, требующей повышения,
// дальше все операции идут по именованной трубе без повторных запросов UAC.
// Демон сам завершается, когда завершается родительский процесс (см. DaemonServer в AdminHelper).
internal sealed class DaemonElevatedTransport : IElevatedTransport, IDisposable
{
    private const int ConnectTimeoutMs = 10000;
    private const int ErrorCancelledByUser = 1223;

    private readonly object _lock = new();
    private readonly Func<string?> _helperPathProvider;
    private readonly DaemonProcessStarter _daemonStarter;

    private Process? _daemonProcess;
    private string? _pipeName;
    private bool _disposed;

    internal DaemonElevatedTransport(
        Func<string?>? helperPathProvider = null,
        DaemonProcessStarter? daemonStarter = null)
    {
        _helperPathProvider = helperPathProvider ?? ResolveHelperPathDefault;
        _daemonStarter = daemonStarter ?? DefaultDaemonStarter;
    }

    public bool Execute(ElevationRequest request, out ElevationResult? result, out string? errorMessage)
    {
        result = null;
        errorMessage = null;
        if (_disposed)
        {
            errorMessage = "Helper повышения прав уже завершён.";
            return false;
        }

        if (!EnsureDaemon(out errorMessage)) return false;

        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName!, PipeDirection.InOut);
            client.Connect(ConnectTimeoutMs);
            using var writer = new StreamWriter(client, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, leaveOpen: true);

            writer.WriteLine(JsonSerializer.Serialize(request));
            string? line = reader.ReadLine();
            if (string.IsNullOrWhiteSpace(line))
            {
                errorMessage = "Helper повышения прав не вернул результат.";
                InvalidateDaemon();
                return false;
            }

            result = JsonSerializer.Deserialize<ElevationResult>(line);
            if (result == null)
            {
                errorMessage = "Helper вернул пустой результат.";
                InvalidateDaemon();
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            InvalidateDaemon();
            return false;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            if (_daemonProcess != null)
            {
                // Из невышененного родителя Kill повышенного демона обычно недоступен — тогда демон
                // завершится сам по наблюдению за родителем. Попытка нужна тестам и обычному завершению.
                try { _daemonProcess.Kill(); } catch { }
                try { _daemonProcess.Dispose(); } catch { }
                _daemonProcess = null;
            }
            _pipeName = null;
        }
    }

    private bool EnsureDaemon(out string? errorMessage)
    {
        lock (_lock)
        {
            errorMessage = null;
            if (_daemonProcess != null && !_daemonProcess.HasExited)
            {
                return true;
            }

            try { _daemonProcess?.Dispose(); } catch { }
            _daemonProcess = null;

            string? helperPath = _helperPathProvider();
            if (string.IsNullOrWhiteSpace(helperPath) || !File.Exists(helperPath))
            {
                errorMessage = $"Helper повышения прав не найден: {ElevationHelper.HelperExeFileName}. Переустановите приложение.";
                return false;
            }

            string pipeName = $"CapricornAdminHelper.{Guid.NewGuid():N}";
            if (!_daemonStarter(helperPath, pipeName, Environment.ProcessId, out Process? process, out errorMessage)
                || process == null)
            {
                _daemonProcess = null;
                return false;
            }

            _pipeName = pipeName;
            _daemonProcess = process;
            return true;
        }
    }

    private void InvalidateDaemon()
    {
        lock (_lock)
        {
            try { _daemonProcess?.Dispose(); } catch { }
            _daemonProcess = null;
            _pipeName = null;
        }
    }

    private static string? ResolveHelperPathDefault()
    {
        string candidate = Path.Combine(AppContext.BaseDirectory, ElevationHelper.HelperExeFileName);
        return File.Exists(candidate) ? candidate : null;
    }

    private static bool DefaultDaemonStarter(
        string helperExePath,
        string pipeName,
        int parentPid,
        out Process? process,
        out string? errorMessage)
    {
        process = null;
        errorMessage = null;
        try
        {
            process = Process.Start(new ProcessStartInfo
            {
                FileName = helperExePath,
                Arguments = $"--daemon \"{pipeName}\" {parentPid}",
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            if (process == null)
            {
                errorMessage = "Не удалось запустить helper с повышенными правами.";
                return false;
            }

            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelledByUser)
        {
            errorMessage = "Повышение прав отменено пользователем.";
            return false;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }
}
