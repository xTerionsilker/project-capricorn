using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public static partial class ModAssetService
{
    private const int MaxArchiveEntries = 2000;
    private const int MaxArchiveEntryBytes = 64 * 1024 * 1024;
    private const long MaxArchiveTotalBytes = 256L * 1024 * 1024;

    /// <summary>Импортирует паки из ZIP в mods/packs, проверяя манифесты и безопасность путей.</summary>
    public static ModPackageResult ImportPackages(string zipPath, string? modsRootFolder = null)
    {
        if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
            return ModPackageResult.Fail("ZIP-файл не найден.");
        if (!string.Equals(Path.GetExtension(zipPath), ".zip", StringComparison.OrdinalIgnoreCase))
            return ModPackageResult.Fail("Ожидается файл с расширением .zip.");

        string packsRoot = Path.Combine(ResolveRoot(modsRootFolder), "packs");
        string stagingRoot = Path.Combine(packsRoot, ".import-" + Guid.NewGuid().ToString("N"));
        var movedDirectories = new List<string>();

        try
        {
            using ZipArchive archive = ZipFile.OpenRead(zipPath);
            List<ZipArchiveEntry> entries = archive.Entries.ToList();
            if (entries.Count > MaxArchiveEntries)
                return ModPackageResult.Fail("Слишком много файлов в архиве.");
            if (entries.Sum(e => e.Length) > MaxArchiveTotalBytes)
                return ModPackageResult.Fail("Архив слишком большой.");

            foreach (ZipArchiveEntry entry in entries)
            {
                if (entry.Length > MaxArchiveEntryBytes)
                    return ModPackageResult.Fail($"Файл '{entry.FullName}' превышает лимит 64 МБ.");
                if (!IsSafeArchivePath(entry.FullName))
                    return ModPackageResult.Fail($"Небезопасный путь в архиве: '{entry.FullName}'.");
            }

            var detected = DetectPackages(archive, out var detectionErrors);
            if (detectionErrors.Count > 0) return ModPackageResult.Fail(detectionErrors);

            Directory.CreateDirectory(packsRoot);
            var prepared = new List<(string Id, string StagingPath, string FinalPath)>();
            var knownIds = new HashSet<string>(
                LoadCatalog(modsRootFolder).Packs.Select(p => p.Id), StringComparer.OrdinalIgnoreCase);

            foreach (var package in detected)
            {
                var errors = ModManifestValidator.Validate(package.Manifest);
                if (errors.Count > 0) return ModPackageResult.Fail(errors);
                if (!ModManifestValidator.IsAppVersionCompatible(
                        package.Manifest, CurrentAppVersion, out string? reason))
                    return ModPackageResult.Fail(reason ?? "Пак несовместим с этой версией Капри.");
                if (!knownIds.Add(package.Manifest.Id))
                    return ModPackageResult.Fail($"Пак '{package.Manifest.Id}' уже установлен или дублируется в архиве.");

                string stagingPath = Path.Combine(stagingRoot, package.Manifest.Id);
                ExtractPackage(archive, package.Prefix, stagingPath);
                prepared.Add((package.Manifest.Id, stagingPath,
                    Path.Combine(packsRoot, package.Manifest.Id)));
            }

            foreach (var package in prepared)
            {
                if (Directory.Exists(package.FinalPath))
                    return ModPackageResult.Fail($"Пак '{package.Id}' уже установлен.");
            }

            foreach (var package in prepared)
            {
                Directory.Move(package.StagingPath, package.FinalPath);
                movedDirectories.Add(package.FinalPath);
            }
            return ModPackageResult.Ok(prepared.Select(p => p.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            foreach (string directory in movedDirectories)
            {
                try { Directory.Delete(directory, recursive: true); } catch { }
            }
            return ModPackageResult.Fail($"Ошибка импорта: {ex.Message}");
        }
        finally
        {
            try { if (Directory.Exists(stagingRoot)) Directory.Delete(stagingRoot, recursive: true); } catch { }
        }
    }

    private readonly record struct DetectedPackage(string Prefix, ModManifest Manifest);

    private static List<DetectedPackage> DetectPackages(ZipArchive archive, out List<string> errors)
    {
        errors = [];
        var result = new List<DetectedPackage>();
        var files = archive.Entries
            .Where(e => !e.FullName.EndsWith('/'))
            .Select(e => (Entry: e, Path: NormalizeArchivePath(e.FullName)))
            .ToList();

        var rootManifest = files.FirstOrDefault(f => f.Path == "manifest.json");
        if (rootManifest.Entry is not null)
        {
            ModManifest? manifest = ParseManifestEntry(rootManifest.Entry, errors);
            if (manifest is not null) result.Add(new DetectedPackage(string.Empty, manifest));
            return result;
        }

        foreach (var group in files
                     .Where(f => f.Path.Contains('/'))
                     .GroupBy(f => f.Path[..f.Path.IndexOf('/')], StringComparer.OrdinalIgnoreCase))
        {
            var manifestEntry = group.FirstOrDefault(f =>
                f.Path.Equals(group.Key + "/manifest.json", StringComparison.OrdinalIgnoreCase));
            if (manifestEntry.Entry is null) continue;
            ModManifest? manifest = ParseManifestEntry(manifestEntry.Entry, errors);
            if (manifest is not null) result.Add(new DetectedPackage(group.Key + "/", manifest));
        }

        if (result.Count == 0 && errors.Count == 0)
            errors.Add("В архиве не найден manifest.json ни в корне, ни в папке пака.");
        return result;
    }

    private static ModManifest? ParseManifestEntry(ZipArchiveEntry entry, List<string> errors)
    {
        try
        {
            using var reader = new StreamReader(entry.Open());
            var manifest = JsonSerializer.Deserialize<ModManifest>(reader.ReadToEnd(), ManifestReadOptions);
            if (manifest is null) errors.Add("manifest.json пуст или не содержит объект.");
            return manifest;
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException)
        {
            errors.Add($"Ошибка чтения manifest.json: {ex.Message}");
            return null;
        }
    }

    private static void ExtractPackage(ZipArchive archive, string prefix, string stagingPath)
    {
        Directory.CreateDirectory(stagingPath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string path = NormalizeArchivePath(entry.FullName);
            if (entry.FullName.EndsWith('/')
                || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;

            string relative = path[prefix.Length..];
            if (!IsSafeArchivePath(relative) || IsIgnoredPath(relative)) continue;

            string target = Path.GetFullPath(Path.Combine(stagingPath,
                relative.Replace('/', Path.DirectorySeparatorChar)));
            if (!IsWithinDirectory(target, stagingPath)) continue;

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: true);
        }
    }

    /// <summary>Экспортирует выбранные паки в ZIP (каждый пак — отдельная папка внутри архива).</summary>
    public static ModPackageResult ExportPackages(
        IEnumerable<string> ids, string outputZipPath, string? modsRootFolder = null)
    {
        var requested = ids
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (requested.Count == 0) return ModPackageResult.Fail("Не выбраны паки для экспорта.");
        if (string.IsNullOrWhiteSpace(outputZipPath))
            return ModPackageResult.Fail("Не указан путь ZIP-файла.");

        ModCatalog catalog = LoadCatalog(modsRootFolder);
        var packs = new List<ModPackInfo>();
        var errors = new List<string>();
        foreach (string id in requested)
        {
            ModPackInfo? pack = catalog.Packs
                .FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (pack is null) errors.Add($"Пак '{id}' не установлен.");
            else packs.Add(pack);
        }
        if (errors.Count > 0) return ModPackageResult.Fail(errors);

        string fullPath = Path.GetFullPath(outputZipPath);
        try
        {
            string? parent = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            using ZipArchive archive = ZipFile.Open(fullPath, ZipArchiveMode.Create);
            foreach (ModPackInfo pack in packs)
            {
                foreach (string file in Directory.EnumerateFiles(
                             pack.FolderPath, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(pack.FolderPath, file)
                        .Replace('\\', '/');
                    if (IsIgnoredPath(relative)) continue;
                    archive.CreateEntryFromFile(
                        file, pack.Id + "/" + relative, CompressionLevel.Optimal);
                }
            }
            return ModPackageResult.Ok(packs.Select(p => p.Id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { if (File.Exists(fullPath)) File.Delete(fullPath); } catch { }
            return ModPackageResult.Fail($"Ошибка экспорта: {ex.Message}");
        }
    }

    private static string NormalizeArchivePath(string path)
    {
        string normalized = path.Replace('\\', '/').TrimEnd('/');
        while (normalized.StartsWith("./", StringComparison.Ordinal)) normalized = normalized[2..];
        return normalized.TrimStart('/');
    }

    private static bool IsSafeArchivePath(string path) =>
        ModManifestValidator.IsSafeRelativePath(path)
        && !NormalizeArchivePath(path).StartsWith("__MACOSX", StringComparison.OrdinalIgnoreCase);

    private static bool IsIgnoredPath(string relative)
    {
        string[] segments = relative.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Any(s =>
            s is "Thumbs.db" or ".DS_Store" or "__MACOSX" or ".git"
            || s.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsWithinDirectory(string fullPath, string directory)
    {
        string root = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase);
    }
}
