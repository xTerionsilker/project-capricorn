using System.IO;
using System.Security;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public class AutoStartService
{
    public const string DefaultRegistryRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultAppValueName = "ProjectCapricorn";

    private readonly string _registryKeyPath;
    private readonly string _valueName;
    private readonly Func<string?> _executablePathProvider;

    public AutoStartService(
        string registryKeyPath = DefaultRegistryRunKeyPath,
        string valueName = DefaultAppValueName,
        Func<string?>? executablePathProvider = null)
    {
        _registryKeyPath = registryKeyPath;
        _valueName = valueName;
        _executablePathProvider = executablePathProvider ?? (() => Environment.ProcessPath);
    }

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_registryKeyPath, writable: false);
            if (key?.GetValue(_valueName) is not string rawValue || string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            string? expectedPath = _executablePathProvider();
            if (string.IsNullOrWhiteSpace(expectedPath))
            {
                return true;
            }

            string configuredPath = ExtractExecutablePath(rawValue);
            return string.Equals(configuredPath, expectedPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public bool TrySetEnabled(bool enabled, out string? errorMessage)
    {
        errorMessage = null;
        try
        {
            if (enabled)
            {
                string? exePath = _executablePathProvider();
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    errorMessage = "Не удалось определить путь к исполняемому файлу.";
                    return false;
                }

                using RegistryKey key = Registry.CurrentUser.CreateSubKey(_registryKeyPath, writable: true);
                key.SetValue(_valueName, $"\"{exePath}\"", RegistryValueKind.String);
                return true;
            }

            using RegistryKey? runKey = Registry.CurrentUser.OpenSubKey(_registryKeyPath, writable: true);
            runKey?.DeleteValue(_valueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    private static string ExtractExecutablePath(string rawValue)
    {
        string trimmed = rawValue.Trim();
        if (trimmed.StartsWith('"'))
        {
            int closingQuote = trimmed.IndexOf('"', 1);
            if (closingQuote > 1)
            {
                return trimmed[1..closingQuote];
            }
        }

        return trimmed;
    }
}
