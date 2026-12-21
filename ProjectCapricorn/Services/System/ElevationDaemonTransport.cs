using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text.Json;
using ProjectCapricorn.ElevationProtocol;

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
// дальше все операции идут через именованную трубу без повторных запросов UAC.
// Трубу слушает это (невышенное) приложение, демон подключается клиентом — иначе Windows
// режет доступ невышенному клиенту к трубе повышенного сервера (ACL/MIC, "Access is denied").
// Демон сам завершается, когда завершается родительский процесс (см. DaemonClient в AdminHelper).
internal sealed class DaemonElevatedTransport : IElevatedTransport, IDisposable
{
    private const int DaemonConnectTimeoutMs = 30000;
    private const int ResponseTimeoutMs = 185000;
    private const int ErrorCancelledByUser = 1223;

    private readonly object _lock = new();
    private readonly object _executionLock = new();
    private readonly Func<string?> _helperPathProvider;
    private readonly DaemonProcessStarter _daemonStarter;
    private readonly int _responseTimeoutMs;

    private Process? _daemonProcess;
    private string? _pipeName;
    private bool _disposed;

    internal DaemonElevatedTransport(
        Func<string?>? helperPathProvider = null,
        DaemonProcessStarter? daemonStarter = null,
        int responseTimeoutMs = ResponseTimeoutMs)
    {
        _helperPathProvider = helperPathProvider ?? ResolveHelperPathDefault;
        _daemonStarter = daemonStarter ?? DefaultDaemonStarter;
        _responseTimeoutMs = responseTimeoutMs;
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

        lock (_executionLock)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    _pipeName!,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                try
                {
                    server.WaitForConnectionAsync().WaitAsync(TimeSpan.FromMilliseconds(DaemonConnectTimeoutMs))
                        .GetAwaiter().GetResult();
                }
                catch (TimeoutException)
                {
                    errorMessage = "Helper повышения прав не подключился вовремя.";
                    InvalidateDaemon();
                    return false;
                }

                if (!IsExpectedClient(server))
                {
                    errorMessage = "Подключение helper'а не прошло проверку процесса.";
                    InvalidateDaemon();
                    return false;
                }

                using var writer = new StreamWriter(server, leaveOpen: true) { AutoFlush = true };
                using var reader = new StreamReader(server, leaveOpen: true);
                writer.WriteLine(JsonSerializer.Serialize(request));
                string? line;
                try
                {
                    using var responseTimeout = new CancellationTokenSource(_responseTimeoutMs);
                    line = reader.ReadLineAsync(responseTimeout.Token).AsTask().GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    errorMessage = "Helper повышения прав не вернул результат за отведённое время.";
                    return false;
                }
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
                try { if (_daemonProcess.Id != Environment.ProcessId) _daemonProcess.Kill(); } catch { }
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

    private bool IsExpectedClient(NamedPipeServerStream server)
    {
        int? daemonPid;
        lock (_lock)
        {
            daemonPid = _daemonProcess?.Id;
        }

        try
        {
            return daemonPid != null
                && GetNamedPipeClientProcessId(server.SafePipeHandle.DangerousGetHandle(), out int clientPid)
                && clientPid == daemonPid.Value;
        }
        catch
        {
            return false;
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

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(IntPtr pipeHandle, out int clientProcessId);
}
