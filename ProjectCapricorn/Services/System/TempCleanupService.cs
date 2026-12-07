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
        var stats = new CleanupCounters();
        var processed = new List<string>();

        foreach (string root in targetDirectories)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            processed.Add(root);
            FileCleanupHelper.DeleteDirectoryTree(root, deleteSelf: false, ref stats);
        }

        return new TempCleanupResult(
            stats.DeletedFiles,
            stats.DeletedDirectories,
            stats.SkippedEntries,
            stats.FreedBytes,
            processed);
    }

    public static string FormatSize(long bytes) => FileCleanupHelper.FormatSize(bytes);
}