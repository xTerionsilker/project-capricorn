using System.IO;

namespace ProjectCapricorn.Services;

/// <summary>
/// Счётчики результатов безопасного удаления файлов и каталогов.
/// </summary>
internal struct CleanupCounters
{
    public int DeletedFiles;
    public int DeletedDirectories;
    public int SkippedEntries;
    public long FreedBytes;
}

/// <summary>
/// Общие операции безопасного удаления файлов/каталогов и форматирования объёма.
/// </summary>
internal static class FileCleanupHelper
{
    public static void TryDeleteFile(string filePath, ref CleanupCounters stats)
    {
        try
        {
            var info = new FileInfo(filePath);
            long size = info.Exists ? info.Length : 0;
            if (info.IsReadOnly) info.IsReadOnly = false;
            File.Delete(filePath);
            stats.DeletedFiles++;
            stats.FreedBytes += size;
        }
        catch
        {
            stats.SkippedEntries++;
        }
    }

    public static void DeleteDirectoryTree(string directoryPath, bool deleteSelf, ref CleanupCounters stats)
    {
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(directoryPath); }
        catch
        {
            stats.SkippedEntries++;
            return;
        }

        foreach (string file in files)
        {
            TryDeleteFile(file, ref stats);
        }

        IEnumerable<string> subDirs;
        try { subDirs = Directory.EnumerateDirectories(directoryPath); }
        catch
        {
            stats.SkippedEntries++;
            return;
        }

        foreach (string subDir in subDirs)
        {
            DeleteDirectoryTree(subDir, deleteSelf: true, ref stats);
        }

        if (!deleteSelf) return;

        try
        {
            Directory.Delete(directoryPath, recursive: false);
            stats.DeletedDirectories++;
        }
        catch
        {
            stats.SkippedEntries++;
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
