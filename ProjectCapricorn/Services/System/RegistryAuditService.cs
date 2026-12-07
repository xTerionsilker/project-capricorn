using System.Buffers;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public enum RegistryIssueKind
{
    BrokenPath,
    AnomalousPath,
    JunkPath
}

public sealed record RegistryIssue(
    string RegistryPath,
    string ValueName,
    string RawValue,
    RegistryIssueKind Kind,
    string Reason);

public interface IRegistryAuditService
{
    Task<IReadOnlyList<RegistryIssue>> ScanAsync();
    IReadOnlyList<RegistryIssue> Scan();
}

public sealed partial class RegistryAuditService : IRegistryAuditService
{
    private static readonly string[] ExecutableExtensions =
        [".exe", ".dll", ".sys", ".bat", ".cmd", ".msi", ".ps1", ".vbs", ".msc", ".cpl", ".scr"];

    [GeneratedRegex(@"%[A-Za-z0-9_()]+%")]
    private static partial Regex UnexpandedEnvVarRegex();

    public Task<IReadOnlyList<RegistryIssue>> ScanAsync() => Task.Run(Scan);

    public IReadOnlyList<RegistryIssue> Scan()
    {
        var issues = new List<RegistryIssue>();

        ScanRunKey(Registry.CurrentUser, @"HKEY_CURRENT_USER", @"Software\Microsoft\Windows\CurrentVersion\Run", issues);
        ScanRunKey(Registry.CurrentUser, @"HKEY_CURRENT_USER", @"Software\Microsoft\Windows\CurrentVersion\RunOnce", issues);
        ScanRunKey(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", issues);
        ScanRunKey(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", issues);
        ScanRunKey(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", issues);

        ScanAppPaths(Registry.CurrentUser, @"HKEY_CURRENT_USER", @"Software\Microsoft\Windows\CurrentVersion\App Paths", issues);
        ScanAppPaths(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths", issues);

        ScanUninstall(Registry.CurrentUser, @"HKEY_CURRENT_USER", @"Software\Microsoft\Windows\CurrentVersion\Uninstall", issues);
        ScanUninstall(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", issues);
        ScanUninstall(Registry.LocalMachine, @"HKEY_LOCAL_MACHINE", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", issues);

        ScanServices(issues);
        ScanSharedDlls(issues);

        return issues;
    }

    private static void ScanRunKey(RegistryKey root, string rootName, string subKeyPath, List<RegistryIssue> issues)
    {
        using var key = OpenSubKeyReadOnly(root, subKeyPath);
        if (key == null) return;

        string fullPath = $@"{rootName}\{subKeyPath}";
        foreach (string valueName in key.GetValueNames())
        {
            if (key.GetValue(valueName) is not string raw) continue;
            var issue = AnalyzePathValue(fullPath, string.IsNullOrEmpty(valueName) ? "(Default)" : valueName, raw);
            if (issue != null) issues.Add(issue);
        }
    }

    private static void ScanAppPaths(RegistryKey root, string rootName, string subKeyPath, List<RegistryIssue> issues)
    {
        using var baseKey = OpenSubKeyReadOnly(root, subKeyPath);
        if (baseKey == null) return;

        foreach (string appName in baseKey.GetSubKeyNames())
        {
            using var appKey = OpenSubKeyReadOnly(baseKey, appName);
            if (appKey == null) continue;

            string fullPath = $@"{rootName}\{subKeyPath}\{appName}";
            if (appKey.GetValue(string.Empty) is string exePath)
            {
                var issue = AnalyzePathValue(fullPath, "(Default)", exePath);
                if (issue != null) issues.Add(issue);
            }
        }
    }

    private static void ScanUninstall(RegistryKey root, string rootName, string subKeyPath, List<RegistryIssue> issues)
    {
        using var baseKey = OpenSubKeyReadOnly(root, subKeyPath);
        if (baseKey == null) return;

        string[] targetValues = ["InstallLocation", "DisplayIcon", "UninstallString"];
        foreach (string entryName in baseKey.GetSubKeyNames())
        {
            using var entryKey = OpenSubKeyReadOnly(baseKey, entryName);
            if (entryKey == null) continue;

            string fullPath = $@"{rootName}\{subKeyPath}\{entryName}";
            foreach (string valueName in targetValues)
            {
                if (entryKey.GetValue(valueName) is not string raw || string.IsNullOrWhiteSpace(raw)) continue;
                var issue = AnalyzePathValue(fullPath, valueName, raw);
                if (issue != null) issues.Add(issue);
            }
        }
    }

    private static void ScanServices(List<RegistryIssue> issues)
    {
        const string subKeyPath = @"SYSTEM\CurrentControlSet\Services";
        using var baseKey = OpenSubKeyReadOnly(Registry.LocalMachine, subKeyPath);
        if (baseKey == null) return;

        foreach (string serviceName in baseKey.GetSubKeyNames())
        {
            using var serviceKey = OpenSubKeyReadOnly(baseKey, serviceName);
            if (serviceKey == null) continue;

            if (serviceKey.GetValue("ImagePath") is not string raw) continue;
            string fullPath = $@"HKEY_LOCAL_MACHINE\{subKeyPath}\{serviceName}";
            var issue = AnalyzePathValue(fullPath, "ImagePath", raw);
            if (issue != null) issues.Add(issue);
        }
    }

    private static void ScanSharedDlls(List<RegistryIssue> issues)
    {
        const string subKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\SharedDLLs";
        using var key = OpenSubKeyReadOnly(Registry.LocalMachine, subKeyPath);
        if (key == null) return;

        string fullPath = $@"HKEY_LOCAL_MACHINE\{subKeyPath}";
        foreach (string valueName in key.GetValueNames())
        {
            if (string.IsNullOrWhiteSpace(valueName)) continue;
            var issue = AnalyzePathValue(fullPath, valueName, valueName);
            if (issue != null) issues.Add(issue);
        }
    }

    private static RegistryKey? OpenSubKeyReadOnly(RegistryKey root, string path)
    {
        try
        {
            return root.OpenSubKey(path, writable: false);
        }
        catch
        {
            return null;
        }
    }

    public static RegistryIssue? AnalyzePathValue(
        string registryPath,
        string valueName,
        string? rawValue,
        Func<string, bool>? pathExists = null)
    {
        if (rawValue == null) return null;

        string trimmed = rawValue.Trim();
        if (trimmed.Length == 0)
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.JunkPath, "Пустое значение пути");
        }

        if (HasUnpairedQuotes(trimmed))
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.AnomalousPath, "Непарные кавычки в пути");
        }

        string? extracted = ExtractCandidatePath(trimmed);
        if (extracted == null) return null;

        if (UnexpandedEnvVarRegex().IsMatch(extracted))
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.AnomalousPath, $"Нераскрытая переменная среды: {extracted}");
        }

        if (HasInvalidPathCharacters(extracted))
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.AnomalousPath, $"Недопустимые символы в пути: {extracted}");
        }

        if (extracted.Contains(@"\Temp\", StringComparison.OrdinalIgnoreCase)
            || extracted.Contains(@"\Tmp\", StringComparison.OrdinalIgnoreCase))
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.JunkPath, $"Ссылка на временный каталог: {extracted}");
        }

        Func<string, bool> exists = pathExists ?? DefaultPathExists;
        if (!exists(extracted))
        {
            return new RegistryIssue(registryPath, valueName, rawValue, RegistryIssueKind.BrokenPath, $"Путь не найден: {extracted}");
        }

        return null;
    }

    private static string? ExtractCandidatePath(string trimmed)
    {
        string candidate;
        if (trimmed.StartsWith('"'))
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote <= 1) return null;
            candidate = trimmed[1..endQuote];
        }
        else
        {
            candidate = trimmed;
        }

        if (candidate.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            candidate = candidate[4..];
        }

        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (candidate.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
        {
            candidate = Path.Combine(windowsDir, candidate[12..]);
        }
        else if (candidate.StartsWith(@"SystemRoot\", StringComparison.OrdinalIgnoreCase))
        {
            candidate = Path.Combine(windowsDir, candidate[11..]);
        }
        else if (candidate.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase)
            || candidate.StartsWith(@"syswow64\", StringComparison.OrdinalIgnoreCase))
        {
            candidate = Path.Combine(windowsDir, candidate);
        }

        candidate = Environment.ExpandEnvironmentVariables(candidate).Trim();

        // Убираем индекс иконки вида "C:\app.exe,0" или "C:\app.exe,-101"
        int commaIdx = candidate.LastIndexOf(',');
        if (commaIdx > 2 && int.TryParse(candidate[(commaIdx + 1)..].Trim(), out _))
        {
            candidate = candidate[..commaIdx].Trim();
        }

        // Если путь не в кавычках и содержит аргументы после расширения (.exe / .dll / ...), обрезаем аргументы
        if (!trimmed.StartsWith('"'))
        {
            foreach (string ext in ExecutableExtensions)
            {
                int extIdx = candidate.IndexOf(ext + " ", StringComparison.OrdinalIgnoreCase);
                if (extIdx > 0)
                {
                    candidate = candidate[..(extIdx + ext.Length)];
                    break;
                }
            }
        }

        // Голые имена системных утилит без пути (например, "msiexec /X{...}") не считаем битыми
        if (!candidate.Contains('\\') && !candidate.Contains('/') && !candidate.Contains(':'))
        {
            return null;
        }

        return candidate;
    }

    private static readonly SearchValues<char> InvalidPathChars = SearchValues.Create(Path.GetInvalidPathChars());
    private static readonly SearchValues<char> ExtraInvalidChars = SearchValues.Create("*?<>|");
    private static readonly string WindowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private static bool HasUnpairedQuotes(ReadOnlySpan<char> value)
    {
        bool odd = false;
        foreach (char c in value)
        {
            if (c == '"') odd = !odd;
        }
        return odd;
    }

    private static bool HasInvalidPathCharacters(string path)
    {
        ReadOnlySpan<char> span = path;
        if (span.IndexOfAny(InvalidPathChars) >= 0) return true;
        // Двоеточие допустимо только в позиции диска (C:\...)
        int firstColon = span.IndexOf(':');
        if (firstColon >= 0 && (firstColon != 1 || span[(firstColon + 1)..].IndexOf(':') >= 0))
        {
            return true;
        }
        return span.IndexOfAny(ExtraInvalidChars) >= 0;
    }

    private static bool DefaultPathExists(string path) => File.Exists(path) || Directory.Exists(path);
}