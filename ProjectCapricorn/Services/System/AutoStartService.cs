using System;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;

namespace ProjectCapricorn.Services;

public interface IAutoStartService
{
    bool IsEnabled();
    bool TrySetEnabled(bool enabled, out string? errorMessage);
}

public class AutoStartService : IAutoStartService
{
    public const string DefaultTaskName = "ProjectCapricorn";
    private const string TaskXmlNamespace = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    private readonly string _taskName;
    private readonly Func<string?> _executablePathProvider;
    private readonly Func<string, bool> _fileExists;
    private readonly TaskCommandRunner _commandRunner;
    private readonly Func<string> _currentUserProvider;

    public AutoStartService(
        string taskName = DefaultTaskName,
        Func<string?>? executablePathProvider = null,
        Func<string, bool>? fileExists = null,
        TaskCommandRunner? commandRunner = null,
        Func<string>? currentUserProvider = null,
        IElevationHelper? elevationHelper = null)
    {
        _taskName = taskName;
        _executablePathProvider = executablePathProvider ?? (() => Environment.ProcessPath);
        _fileExists = fileExists ?? File.Exists;
        IElevationHelper elevation = elevationHelper ?? new ElevationHelper();
        _commandRunner = commandRunner ?? elevation.RunSchtasks;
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
                    errorMessage = TaskSchedulerHelper.FormatCommandError("Не удалось удалить задачу автозагрузки.", deleteResult);
                    return false;
                }
            }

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
                errorMessage = TaskSchedulerHelper.FormatCommandError("Не удалось создать задачу автозагрузки.", createResult);
                return false;
            }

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
}