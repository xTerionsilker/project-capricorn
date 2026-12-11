using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ProjectCapricorn.Services;

// Итог полного удаления: шаги, которые не удалось выполнить (для предупреждения пользователю),
// и флаг запуска повышенного скрипта самоудаления папки приложения.
public sealed record UninstallResult(IReadOnlyList<string> Errors, bool SelfDeleteLaunched)
{
    public bool FullySucceeded => Errors.Count == 0;
}

public interface IUninstallService
{
    UninstallResult ExecuteUninstall(
        Action? restoreSystemState = null,
        Action? removeAutoStart = null,
        Action? removeDefenderExclusion = null,
        Action? releaseLocks = null,
        string? appDataDir = null,
        string? updateTempDir = null,
        string? appBaseDir = null,
        string? tempDirectory = null,
        bool launchSelfDeleteScript = true);
}

public sealed class UninstallService : IUninstallService
{
    // Временные скрипты/XML операций [ADMIN]; осиротевшие после аварийного завершения подметаются при удалении.
    private static readonly string[] TempOrphanFilePrefixes =
    [
        "capricorn-autostart-",
        "capricorn-usb-",
        "capricorn-defender-",
        "capricorn-uninstall-"
    ];

    private readonly IElevationHelper _elevationHelper;

    public UninstallService(IElevationHelper? elevationHelper = null)
    {
        _elevationHelper = elevationHelper ?? new ElevationHelper();
    }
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
        // Повторяем снос до 30 секунд: повышенный демон CapricornAdminHelper может ещё завершаться
        // после выхода основного приложения и держать свой exe в удаляемой папке.
        return $$"""
            $ErrorActionPreference = 'SilentlyContinue'
            Wait-Process -Id {{pid}} -Timeout 30 -ErrorAction SilentlyContinue
            Start-Sleep -Milliseconds 350
            $target = '{{Esc(targetDir)}}'
            for ($attempt = 0; $attempt -lt 120 -and (Test-Path -LiteralPath $target); $attempt++) {
                Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue
                if (Test-Path -LiteralPath $target) { Start-Sleep -Milliseconds 250 }
            }
            Remove-Item -LiteralPath '{{Esc(scriptPath)}}' -Force -ErrorAction SilentlyContinue
            """;
    }

    public UninstallResult ExecuteUninstall(
        Action? restoreSystemState = null,
        Action? removeAutoStart = null,
        Action? removeDefenderExclusion = null,
        Action? releaseLocks = null,
        string? appDataDir = null,
        string? updateTempDir = null,
        string? appBaseDir = null,
        string? tempDirectory = null,
        bool launchSelfDeleteScript = true)
    {
        var errors = new List<string>();

        void InvokeStep(Action? step, string label)
        {
            if (step is null) return;
            try { step(); }
            catch (Exception ex) { errors.Add($"{label}: {ex.Message}"); }
        }

        bool DeleteDirectoryChecked(string path, string label)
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
                // Фиксируем ниже по факту оставшегося каталога.
            }

            if (Directory.Exists(path))
            {
                errors.Add($"{label} не удалены полностью: {path}");
                return false;
            }

            return true;
        }

        InvokeStep(restoreSystemState, "Восстановление системного состояния");
        InvokeStep(removeAutoStart, "Удаление автозапуска");
        InvokeStep(removeDefenderExclusion, "Снятие исключения Defender");
        InvokeStep(releaseLocks, "Освобождение файлов");

        DeleteDirectoryChecked(appDataDir ?? GetAppDataDirectory(), "Данные приложения");
        DeleteDirectoryChecked(updateTempDir ?? GetUpdateTempDirectory(), "Временные файлы обновления");

        string resolvedTempDir = tempDirectory ?? Path.GetTempPath();
        SweepTempOrphans(resolvedTempDir);

        string resolvedBaseDir = (appBaseDir ?? AppContext.BaseDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (!launchSelfDeleteScript) return new UninstallResult(errors, SelfDeleteLaunched: false);
        if (!CanDeleteApplicationDirectory(resolvedBaseDir))
        {
            errors.Add($"Папка приложения не будет удалена автоматически: {resolvedBaseDir}");
            return new UninstallResult(errors, SelfDeleteLaunched: false);
        }

        string scriptPath = Path.Combine(resolvedTempDir, $"capricorn-uninstall-{Guid.NewGuid():N}.ps1");
        bool launched;
        try
        {
            string script = BuildSelfDeleteScript(Environment.ProcessId, resolvedBaseDir, scriptPath);
            File.WriteAllText(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            launched = _elevationHelper.TryRunPowerShellScript(scriptPath, wait: false, out string? launchError);
            if (!launched)
            {
                errors.Add($"Не удалось запустить удаление приложения: {launchError ?? "неизвестная ошибка"}");
                TryDeleteFile(scriptPath);
            }
        }
        catch (Exception ex)
        {
            launched = false;
            errors.Add($"Не удалось запустить удаление приложения: {ex.Message}");
            TryDeleteFile(scriptPath);
        }

        return new UninstallResult(errors, SelfDeleteLaunched: launched);
    }

    private static void SweepTempOrphans(string tempDirectory)
    {
        try
        {
            if (!Directory.Exists(tempDirectory)) return;

            foreach (string filePath in Directory.EnumerateFiles(tempDirectory))
            {
                string name = Path.GetFileName(filePath);
                if (!TempOrphanFilePrefixes.Any(prefix =>
                        name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                TryDeleteFile(filePath);
            }
        }
        catch
        {
            // Подметание TEMP — best effort, не должно блокировать удаление.
        }
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
