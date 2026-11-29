using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public sealed record TaskCommandResult(int ExitCode, string StandardOutput, string StandardError);

public delegate TaskCommandResult TaskCommandRunner(string arguments);

public class AutoStartService
{
    public const string DefaultTaskName = "ProjectCapricorn";
    public const string DefaultRegistryRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultAppValueName = "ProjectCapricorn";
    private const string TaskXmlNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private readonly string _taskName;
    private readonly string _legacyRegistryKeyPath;
    private readonly string _legacyRegistryValueName;
    private readonly Func<string?> _executablePathProvider;
    private readonly Func<string, bool> _fileExists;
    private readonly TaskCommandRunner _commandRunner;
    private readonly Func<string> _currentUserProvider;

    public AutoStartService(
        string taskName = DefaultTaskName,
        string legacyRegistryKeyPath = DefaultRegistryRunKeyPath,
        string legacyRegistryValueName = DefaultAppValueName,
        Func<string?>? executablePathProvider = null,
        Func<string, bool>? fileExists = null,
        TaskCommandRunner? commandRunner = null,
        Func<string>? currentUserProvider = null)
    {
        _taskName = taskName;
        _legacyRegistryKeyPath = legacyRegistryKeyPath;
        _legacyRegistryValueName = legacyRegistryValueName;
        _executablePathProvider = executablePathProvider ?? (() => Environment.ProcessPath);
        _fileExists = fileExists ?? File.Exists;
        _commandRunner = commandRunner ?? RunSchtasks;
        _currentUserProvider = currentUserProvider ?? (() => WindowsIdentity.GetCurrent().Name);
    }

    public bool IsEnabled()
    {
        string? xml = QueryTaskXml();
        if (string.IsNullOrWhiteSpace(xml)) return false;

        return IsTaskXmlEnabledForPath(xml, _executablePathProvider());
    }


    public bool TrySetEnabled(bool enabled, out string? errorMessage)
    {
        errorMessage = null;
        if (!enabled)
        {
            if (QueryTaskXml() != null)
            {
                var deleteResult = _commandRunner($"/Delete /TN \"{_taskName}\" /F");
                if (deleteResult.ExitCode != 0)
                {
                    errorMessage = FormatCommandError("Не удалось удалить задачу автозагрузки.", deleteResult);
                    return false;
                }
            }

            CleanupLegacyRegistryEntry();
            return true;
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

        string taskXml = BuildTaskXml(exePath, _currentUserProvider());
        string tempXmlPath = Path.Combine(Path.GetTempPath(), $"capricorn-autostart-{Guid.NewGuid():N}.xml");
        try
        {
            File.WriteAllText(tempXmlPath, taskXml, Encoding.Unicode);
            var createResult = _commandRunner($"/Create /TN \"{_taskName}\" /XML \"{tempXmlPath}\" /F");
            if (createResult.ExitCode != 0)
            {
                errorMessage = FormatCommandError("Не удалось создать задачу автозагрузки.", createResult);
                return false;
            }

            CleanupLegacyRegistryEntry();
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

    public bool MigrateLegacyRegistryIfNeeded()
    {
        if (!IsLegacyRegistryEnabledForCurrentPath()) return false;
        if (QueryTaskXml() != null)
        {
            CleanupLegacyRegistryEntry();
            return false;
        }

        return TrySetEnabled(true, out _);
    }


    public static string BuildTaskXml(string executablePath, string userId)
    {
        string workingDir = Path.GetDirectoryName(executablePath) ?? string.Empty;
        string escapedUser = SecurityElement.Escape(userId) ?? string.Empty;
        string escapedCommand = SecurityElement.Escape($"\"{executablePath}\"") ?? string.Empty;
        string escapedWorkDir = SecurityElement.Escape(workingDir) ?? string.Empty;

        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="{TaskXmlNamespace}">
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <UserId>{escapedUser}</UserId>
                  <Delay>PT3S</Delay>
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
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>false</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>{escapedCommand}</Command>
                  <WorkingDirectory>{escapedWorkDir}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }

    public static bool IsTaskXmlEnabledForPath(string xml, string? expectedExecutablePath)
    {
        try
        {
            string sanitized = xml.Replace("\0", string.Empty);
            var doc = XDocument.Parse(sanitized);
            XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;

            string? enabledText = doc.Root?.Element(ns + "Settings")?.Element(ns + "Enabled")?.Value;
            if (string.Equals(enabledText, "false", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string? command = doc.Root?
                .Element(ns + "Actions")?
                .Element(ns + "Exec")?
                .Element(ns + "Command")?
                .Value;
            if (string.IsNullOrWhiteSpace(command)) return false;

            if (string.IsNullOrWhiteSpace(expectedExecutablePath)) return true;
            string configuredPath = ExtractExecutablePath(command);
            return string.Equals(configuredPath, expectedExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }


    private string? QueryTaskXml()
    {
        var result = _commandRunner($"/Query /TN \"{_taskName}\" /XML");
        if (result.ExitCode != 0 || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return null;
        }
        return result.StandardOutput;
    }

    private bool IsLegacyRegistryEnabledForCurrentPath()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_legacyRegistryKeyPath, writable: false);
            if (key?.GetValue(_legacyRegistryValueName) is not string rawValue || string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            string? expectedPath = _executablePathProvider();
            if (string.IsNullOrWhiteSpace(expectedPath)) return false;

            return string.Equals(ExtractExecutablePath(rawValue), expectedPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private void CleanupLegacyRegistryEntry()
    {
        try
        {
            using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(_legacyRegistryKeyPath, writable: true);
            runKey?.DeleteValue(_legacyRegistryValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Игнорируем, если доступ к устаревшей ветке реестра ограничен
        }
    }

    private static string ExtractExecutablePath(string rawValue)
    {
        string trimmed = rawValue.Trim();
        if (trimmed.StartsWith('"'))
        {
            int closingQuote = trimmed.IndexOf('"', 1);
            if (closingQuote > 1) return trimmed[1..closingQuote];
        }
        return trimmed;
    }

    private static string FormatCommandError(string prefix, TaskCommandResult result)
    {
        string details = !string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardError.Trim() : result.StandardOutput.Trim();
        return string.IsNullOrWhiteSpace(details) ? prefix : $"{prefix} {details}";
    }

    private static TaskCommandResult RunSchtasks(string arguments)
    {
        var psi = new ProcessStartInfo("schtasks.exe", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var process = Process.Start(psi);
        if (process == null) return new TaskCommandResult(-1, string.Empty, "Не удалось запустить schtasks.exe.");

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return new TaskCommandResult(process.ExitCode, stdout, stderr);
    }
}