using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ProjectCapricorn.Services;

public interface IUninstallService
{
    void ExecuteUninstall(
        Action? restoreSystemState = null,
        Action? removeAutoStart = null,
        Action? releaseLocks = null,
        string? appDataDir = null,
        string? updateTempDir = null,
        string? appBaseDir = null,
        bool launchSelfDeleteScript = true);
}

public sealed class UninstallService : IUninstallService
{
    public static string GetAppDataDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProjectCapricorn");

    public static string GetUpdateTempDirectory() =>
        Path.Combine(Path.GetTempPath(), "ProjectCapricornUpdate");

    public static bool IsDevelopmentDirectory(string? directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath)) return false;

        var dir = new DirectoryInfo(Path.GetFullPath(directoryPath));
        for (int depth = 0; dir != null && depth < 6; depth++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ProjectCapricorn.csproj")) ||
                File.Exists(Path.Combine(dir.FullName, "ProjectCapricorn.slnx")))
            {
                return true;
            }
        }

        return false;
    }

    public static bool CanDeleteApplicationDirectory(string? directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath)) return false;

        string fullPath = Path.GetFullPath(directoryPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? root = Path.GetPathRoot(fullPath)?
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        if (string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase)) return false;
        if (IsDevelopmentDirectory(fullPath)) return false;

        string windowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(windowsDir) &&
            fullPath.StartsWith(windowsDir, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return Directory.Exists(fullPath);
    }

    public static string BuildSelfDeleteScript(int pid, string targetDir, string scriptPath)
    {
        static string Esc(string p) => p.Replace("'", "''");
        return $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            Wait-Process -Id {{pid}} -Timeout 30 -ErrorAction SilentlyContinue
            Start-Sleep -Milliseconds 350
            Remove-Item -Path '{{Esc(targetDir)}}' -Recurse -Force -ErrorAction SilentlyContinue
            Remove-Item -Path '{{Esc(scriptPath)}}' -Force -ErrorAction SilentlyContinue
            """;
    }

    public void ExecuteUninstall(
        Action? restoreSystemState = null,
        Action? removeAutoStart = null,
        Action? releaseLocks = null,
        string? appDataDir = null,
        string? updateTempDir = null,
        string? appBaseDir = null,
        bool launchSelfDeleteScript = true)
    {
        try { restoreSystemState?.Invoke(); } catch { }
        try { removeAutoStart?.Invoke(); } catch { }
        try { releaseLocks?.Invoke(); } catch { }

        TryDeleteDirectory(appDataDir ?? GetAppDataDirectory());
        TryDeleteDirectory(updateTempDir ?? GetUpdateTempDirectory());

        string resolvedBaseDir = (appBaseDir ?? AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!launchSelfDeleteScript || !CanDeleteApplicationDirectory(resolvedBaseDir)) return;

        try
        {
            string scriptPath = Path.Combine(Path.GetTempPath(), $"capricorn-uninstall-{Guid.NewGuid():N}.ps1");
            string script = BuildSelfDeleteScript(Environment.ProcessId, resolvedBaseDir, scriptPath);
            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
        }
        catch
        {
            // Ошибка запуска скрипта самоудаления не должна блокировать завершение приложения
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch
        {
            // Некоторые файлы могут быть временно заняты внешним процессом
        }
    }
}
