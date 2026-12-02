using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace ProjectCapricorn.Services;

public sealed record UsbDriveInfo(
    string DriveLetter,
    string VolumeLabel,
    string VolumeSerial,
    long TotalSizeBytes)
{
    public string DisplayLabel
    {
        get
        {
            string label = string.IsNullOrWhiteSpace(VolumeLabel) ? "USB-накопитель" : VolumeLabel;
            string sizeText = FormatSize(TotalSizeBytes);
            return $"{DriveLetter} — {label} [{VolumeSerial}] ({sizeText})";
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 Б";
        double gb = bytes / (1024.0 * 1024.0 * 1024.0);
        if (gb >= 1.0) return $"{gb:0.#} ГБ";
        double mb = bytes / (1024.0 * 1024.0);
        return $"{mb:0.#} МБ";
    }
}

public interface IUsbTriggerService
{
    IReadOnlyList<UsbDriveInfo> GetRemovableDrives();
    bool IsTargetDrivePresent(string? volumeSerial);
    bool IsEnabled();
    bool TryConfigure(string? volumeSerial, out string? errorMessage);
}

public class UsbTriggerService : IUsbTriggerService
{
    public const string DefaultTaskName = "ProjectCapricorn-UsbTrigger";
    public const string DefaultScriptFileName = "usb-launch.ps1";
    public const string UsbTriggerArg = "--usb-trigger";
    private const string TaskXmlNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private readonly string _taskName;
    private readonly Func<string> _appDataDirProvider;
    private readonly Func<string?> _executablePathProvider;
    private readonly Func<string, bool> _fileExists;
    private readonly TaskCommandRunner _commandRunner;
    private readonly Func<string> _currentUserProvider;
    private readonly Func<IReadOnlyList<UsbDriveInfo>> _drivesProvider;

    public UsbTriggerService(
        string taskName = DefaultTaskName,
        Func<string>? appDataDirProvider = null,
        Func<string?>? executablePathProvider = null,
        Func<string, bool>? fileExists = null,
        TaskCommandRunner? commandRunner = null,
        Func<string>? currentUserProvider = null,
        Func<IReadOnlyList<UsbDriveInfo>>? drivesProvider = null)
    {
        _taskName = taskName;
        _appDataDirProvider = appDataDirProvider ?? UninstallService.GetAppDataDirectory;
        _executablePathProvider = executablePathProvider ?? (() => Environment.ProcessPath);
        _fileExists = fileExists ?? File.Exists;
        _commandRunner = commandRunner ?? RunSchtasks;
        _currentUserProvider = currentUserProvider ?? (() => WindowsIdentity.GetCurrent().Name);
        _drivesProvider = drivesProvider ?? EnumerateRemovableDrives;
    }

    public IReadOnlyList<UsbDriveInfo> GetRemovableDrives() => _drivesProvider();

    public bool IsTargetDrivePresent(string? volumeSerial)
    {
        if (string.IsNullOrWhiteSpace(volumeSerial)) return false;

        string normalized = volumeSerial.Trim();
        foreach (UsbDriveInfo drive in _drivesProvider())
        {
            if (string.Equals(drive.VolumeSerial, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryParseUsbTriggerArgs(string[]? args, out string? volumeSerial)
    {
        volumeSerial = null;
        if (args == null || args.Length == 0) return false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, UsbTriggerArg, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    string candidate = args[i + 1].Trim();
                    if (!string.IsNullOrEmpty(candidate))
                    {
                        volumeSerial = candidate.ToUpperInvariant();
                    }
                }
                return true;
            }

            const string prefix = UsbTriggerArg + "=";
            if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string candidate = arg[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(candidate))
                {
                    volumeSerial = candidate.ToUpperInvariant();
                }
                return true;
            }
        }

        return false;
    }

    public string GetScriptPath() => Path.Combine(_appDataDirProvider(), DefaultScriptFileName);

    public bool IsEnabled()
    {
        var result = _commandRunner($"/Query /TN \"{_taskName}\" /XML");
        return result.ExitCode == 0 && !string.IsNullOrWhiteSpace(result.StandardOutput) && _fileExists(GetScriptPath());
    }

    public bool TryConfigure(string? volumeSerial, out string? errorMessage)
    {
        errorMessage = null;
        string scriptPath = GetScriptPath();

        if (string.IsNullOrWhiteSpace(volumeSerial))
        {
            return TryDisable(scriptPath, out errorMessage);
        }

        string? exePath = _executablePathProvider();
        if (string.IsNullOrWhiteSpace(exePath))
        {
            errorMessage = "Не удалось определить путь к исполняемому файлу.";
            return false;
        }

        if (!_fileExists(exePath))
        {
            errorMessage = $"Исполняемый файл не найден: {exePath}";
            return false;
        }

        string normalizedSerial = volumeSerial.Trim().ToUpperInvariant();
        string scriptContent = BuildUsbWatchScript(normalizedSerial, exePath);
        string taskXml = BuildTaskXml(scriptPath, _currentUserProvider());
        string tempXmlPath = Path.Combine(Path.GetTempPath(), $"capricorn-usb-{Guid.NewGuid():N}.xml");

        try
        {
            string? scriptDir = Path.GetDirectoryName(scriptPath);
            if (!string.IsNullOrWhiteSpace(scriptDir))
            {
                Directory.CreateDirectory(scriptDir);
            }

            File.WriteAllText(scriptPath, scriptContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            File.WriteAllText(tempXmlPath, taskXml, Encoding.Unicode);

            var createResult = _commandRunner($"/Create /TN \"{_taskName}\" /XML \"{tempXmlPath}\" /F");
            if (createResult.ExitCode != 0)
            {
                errorMessage = FormatCommandError("Не удалось создать задачу USB-триггера.", createResult);
                return false;
            }

            // Запускаем задачу сразу, чтобы отслеживание работало в текущей сессии без перелогина
            _commandRunner($"/Run /TN \"{_taskName}\"");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            errorMessage = ex.Message;
            return false;
        }
        finally
        {
            try { if (File.Exists(tempXmlPath)) File.Delete(tempXmlPath); } catch { }
        }
    }

    private bool TryDisable(string scriptPath, out string? errorMessage)
    {
        errorMessage = null;
        var queryResult = _commandRunner($"/Query /TN \"{_taskName}\" /XML");
        if (queryResult.ExitCode == 0)
        {
            _commandRunner($"/End /TN \"{_taskName}\"");
            var deleteResult = _commandRunner($"/Delete /TN \"{_taskName}\" /F");
            if (deleteResult.ExitCode != 0)
            {
                errorMessage = FormatCommandError("Не удалось удалить задачу USB-триггера.", deleteResult);
                return false;
            }
        }

        try
        {
            if (File.Exists(scriptPath))
            {
                File.Delete(scriptPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errorMessage = ex.Message;
            return false;
        }

        return true;
    }

    public static string BuildUsbWatchScript(string volumeSerial, string executablePath)
    {
        static string Esc(string value) => value.Replace("'", "''");
        string workDir = Path.GetDirectoryName(executablePath) ?? string.Empty;

        return $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            $targetSerial = '{{Esc(volumeSerial)}}'
            $exePath = '{{Esc(executablePath)}}'
            $workDir = '{{Esc(workDir)}}'

            Unregister-Event -SourceIdentifier 'CapricornUsbArrival' -ErrorAction SilentlyContinue
            Register-WmiEvent -Class Win32_VolumeChangeEvent -SourceIdentifier 'CapricornUsbArrival' | Out-Null

            while ($true) {
                $evt = Wait-Event -SourceIdentifier 'CapricornUsbArrival'
                Remove-Event -EventIdentifier $evt.EventIdentifier -ErrorAction SilentlyContinue
                $newEvent = $evt.SourceEventArgs.NewEvent
                if ($newEvent.EventType -eq 2 -and $newEvent.DriveName) {
                    $driveId = $newEvent.DriveName.TrimEnd('\')
                    $disk = Get-CimInstance -ClassName Win32_LogicalDisk -Filter "DeviceID='$driveId'" -ErrorAction SilentlyContinue
                    if ($disk -and $disk.VolumeSerialNumber -eq $targetSerial) {
                        Start-Process -FilePath $exePath -WorkingDirectory $workDir -ArgumentList '{{UsbTriggerArg}}', $targetSerial
                    }
                }
            }
            """;
    }

    public static string BuildTaskXml(string scriptPath, string userId)
    {
        string escapedUser = SecurityElement.Escape(userId) ?? string.Empty;
        string escapedArgs = SecurityElement.Escape(
            $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"") ?? string.Empty;

        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="{TaskXmlNamespace}">
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{escapedUser}</UserId>
                  <Delay>PT5S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <UserId>{escapedUser}</UserId>
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>StopExisting</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>true</Hidden>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>powershell.exe</Command>
                  <Arguments>{escapedArgs}</Arguments>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    public static IReadOnlyList<UsbDriveInfo> EnumerateRemovableDrives()
    {
        var drives = new List<UsbDriveInfo>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType != DriveType.Removable || !drive.IsReady) continue;

            if (!GetVolumeInformationW(
                drive.RootDirectory.FullName,
                null,
                0,
                out uint serialNumber,
                out _,
                out _,
                null,
                0) || serialNumber == 0)
            {
                continue;
            }

            string driveLetter = drive.Name.TrimEnd('\\');
            string volumeLabel = drive.VolumeLabel ?? string.Empty;
            drives.Add(new UsbDriveInfo(driveLetter, volumeLabel, serialNumber.ToString("X8", CultureInfo.InvariantCulture), drive.TotalSize));
        }

        return drives;
    }

    private static TaskCommandResult RunSchtasks(string arguments)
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
        if (process == null) return new TaskCommandResult(-1, string.Empty, "Не удалось запустить schtasks.exe");

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit(10000);
        return new TaskCommandResult(process.ExitCode, stdout, stderr);
    }

    private static string FormatCommandError(string prefix, TaskCommandResult result)
    {
        string details = !string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardError.Trim()
            : result.StandardOutput.Trim();
        return string.IsNullOrWhiteSpace(details) ? prefix : $"{prefix} {details}";
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetVolumeInformationW(
        string lpRootPathName,
        [Out] char[]? lpVolumeNameBuffer,
        int nVolumeNameSize,
        out uint lpVolumeSerialNumber,
        out uint lpMaximumComponentLength,
        out uint lpFileSystemFlags,
        [Out] char[]? lpFileSystemNameBuffer,
        int nFileSystemNameSize);
}
