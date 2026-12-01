using System.IO;

namespace ProjectCapricorn.Services;

public sealed record TempCleanupResult(
    int DeletedFiles,
    int DeletedDirectories,
    int SkippedEntries,
    long FreedBytes,
    IReadOnlyList<string> TargetDirectories);

public interface ITempCleanupService
{
    Task<TempCleanupResult> CleanAsync(IReadOnlyList<string>? targetDirectories = null);
}

public sealed class TempCleanupService : ITempCleanupService
{
    public Task<TempCleanupResult> CleanAsync(IReadOnlyList<string>? targetDirectories = null)
    {
        var dirs = targetDirectories ?? GetDefaultTempDirectories();
        return Task.Run(() => Clean(dirs));
    }

    public static IReadOnlyList<string> GetDefaultTempDirectories()
    {
        string?[] candidates =
        [
            Path.GetTempPath(),
            Environment.GetEnvironmentVariable("TEMP", EnvironmentVariableTarget.User),
            Environment.GetEnvironmentVariable("TMP", EnvironmentVariableTarget.User),
            Environment.GetEnvironmentVariable("TEMP", EnvironmentVariableTarget.Machine),
            Environment.GetEnvironmentVariable("TMP", EnvironmentVariableTarget.Machine)
        ];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        foreach (string? raw in candidates)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            try
            {
                string full = Path.GetFullPath(raw.Trim())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (Directory.Exists(full) && seen.Add(full))
                {
                    result.Add(full);
                }
            }
            catch
            {
                // Некорректный путь переменной окружения пропускаем
            }
        }

        return result;
    }

    public static TempCleanupResult Clean(IReadOnlyList<string> targetDirectories)
    {
        int deletedFiles = 0;
        int deletedDirs = 0;
        int skipped = 0;
        long freedBytes = 0;
        var processed = new List<string>();

        foreach (string root in targetDirectories)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            processed.Add(root);
            CleanDirectory(root, deleteSelf: false, ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
        }

        return new TempCleanupResult(deletedFiles, deletedDirs, skipped, freedBytes, processed);
    }

    private static void CleanDirectory(
        string directoryPath,
        bool deleteSelf,
        ref int deletedFiles,
        ref int deletedDirs,
        ref int skipped,
        ref long freedBytes)
    {
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(directoryPath);
        }
        catch
        {
            skipped++;
            return;
        }

        foreach (string file in files)
        {
            try
            {
                var info = new FileInfo(file);
                long size = info.Exists ? info.Length : 0;
                if (info.IsReadOnly) info.IsReadOnly = false;
                File.Delete(file);
                deletedFiles++;
                freedBytes += size;
            }
            catch
            {
                skipped++;
            }
        }

        IEnumerable<string> subDirs;
        try
        {
            subDirs = Directory.EnumerateDirectories(directoryPath);
        }
        catch
        {
            skipped++;
            return;
        }

        foreach (string subDir in subDirs)
        {
            CleanDirectory(subDir, deleteSelf: true, ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
        }

        if (!deleteSelf) return;

        try
        {
            Directory.Delete(directoryPath, recursive: false);
            deletedDirs++;
        }
        catch
        {
            skipped++;
        }
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} Б";
        double kb = bytes / 1024.0;
        if (kb < 1024) return $"{kb:F1} КБ";
        double mb = kb / 1024.0;
        if (mb < 1024) return $"{mb:F1} МБ";
        return $"{mb / 1024.0:F2} ГБ";
    }
}