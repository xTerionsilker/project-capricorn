using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public static partial class ModAssetService
{
    private static readonly JsonSerializerOptions ManifestReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions ManifestWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    /// <summary>Версия приложения, относительно которой проверяется совместимость паков.</summary>
    public static ModVersion CurrentAppVersion { get; } = ResolveCurrentAppVersion();

    private static ModVersion ResolveCurrentAppVersion()
    {
        Version? assemblyVersion = typeof(ModAssetService).Assembly.GetName().Version;
        return ModVersion.TryParse(assemblyVersion?.ToString(), out var version)
            ? version : new ModVersion(1, 9, 0, false);
    }

    /// <summary>Находит все паки в mods/packs и определяет их статус и порядок загрузки.</summary>
    public static ModCatalog LoadCatalog(string? modsRootFolder = null, ModVersion? appVersion = null)
    {
        string packsFolder = Path.Combine(ResolveRoot(modsRootFolder), "packs");
        var packs = new List<ModPackInfo>();
        var errors = new List<string>();
        if (!Directory.Exists(packsFolder)) return new ModCatalog(packs, errors);

        try
        {
            foreach (string folder in Directory.GetDirectories(packsFolder)
                         .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string manifestPath = Path.Combine(folder, "manifest.json");
                if (!File.Exists(manifestPath)) continue;

                ModManifest? manifest = ReadManifestFile(manifestPath);
                if (manifest is null)
                {
                    errors.Add($"Не удалось прочитать {manifestPath}.");
                    continue;
                }

                var issues = ModManifestValidator.Validate(manifest).ToList();
                string id = manifest?.Id ?? Path.GetFileName(folder);
                packs.Add(new ModPackInfo(id, folder, manifest ?? new ModManifest(),
                    issues.Count > 0 ? ModPackStatus.InvalidManifest : ModPackStatus.Compatible, issues));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Не удалось перечислить паки в {packsFolder}: {ex.Message}");
        }

        ModVersion version = appVersion ?? CurrentAppVersion;
        ApplyManifestChecks(packs, version);
        ApplyDependencies(packs);
        AssignLoadOrder(packs);
        return new ModCatalog(packs, errors);
    }

    private static void ApplyManifestChecks(List<ModPackInfo> packs, ModVersion appVersion)
    {
        foreach (ModPackInfo pack in packs)
        {
            if (pack.Status != ModPackStatus.Compatible) continue;

            if (!ModManifestValidator.IsAppVersionCompatible(pack.Manifest, appVersion, out string? reason))
            {
                pack.Status = ModPackStatus.IncompatibleVersion;
                if (!string.IsNullOrWhiteSpace(reason)) pack.Issues = [.. pack.Issues, reason];
            }
            else if (!pack.Manifest.Enabled)
            {
                pack.Status = ModPackStatus.Disabled;
                pack.Issues = [.. pack.Issues, "Пак отключён пользователем."];
            }
        }
    }

    /// <summary>Снимает статус с паков, чьи зависимости отсутствуют, отключены или слишком стары.</summary>
    private static void ApplyDependencies(List<ModPackInfo> packs)
    {
        bool changed;
        do
        {
            changed = false;
            var byId = packs.GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var activeIds = new HashSet<string>(
                packs.Where(p => p.Status == ModPackStatus.Compatible).Select(p => p.Id),
                StringComparer.OrdinalIgnoreCase);

            foreach (ModPackInfo pack in packs.Where(p => p.Status == ModPackStatus.Compatible).ToList())
            {
                foreach (ModDependency dependency in pack.Manifest.Dependencies)
                {
                    string? issue = null;
                    if (!byId.TryGetValue(dependency.Id, out ModPackInfo? found))
                    {
                        issue = $"Зависимость '{dependency.Id}' не установлена.";
                    }
                    else if (!activeIds.Contains(dependency.Id))
                    {
                        issue = found.Status switch
                        {
                            ModPackStatus.Disabled => $"Зависимость '{dependency.Id}' отключена.",
                            ModPackStatus.IncompatibleVersion =>
                                $"Зависимость '{dependency.Id}' несовместима с этой версией Капри.",
                            ModPackStatus.InvalidManifest =>
                                $"У зависимости '{dependency.Id}' некорректный manifest.json.",
                            _ => $"Зависимость '{dependency.Id}' сама не загружается."
                        };
                    }
                    else if (!string.IsNullOrWhiteSpace(dependency.MinVersion)
                             && ModVersion.TryParse(dependency.MinVersion, out var min)
                             && ModVersion.TryParse(found.Manifest.Version, out var actual)
                             && actual.CompareTo(min) < 0)
                    {
                        issue = $"Зависимость '{dependency.Id}' требует версию {min} или новее.";
                    }

                    if (issue is null) continue;
                    pack.Status = ModPackStatus.MissingDependency;
                    pack.Issues = [.. pack.Issues, issue];
                    changed = true;
                    break;
                }
            }
        } while (changed);
    }

    /// <summary>Раскладывает активные паки в порядке «сначала зависимости».</summary>
    private static void AssignLoadOrder(List<ModPackInfo> packs)
    {
        var active = packs.Where(p => p.Status == ModPackStatus.Compatible).ToList();
        var byId = active.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        var indegree = active.ToDictionary(
            p => p.Id,
            p => p.Manifest.Dependencies.Count(d => byId.ContainsKey(d.Id)),
            StringComparer.OrdinalIgnoreCase);
        var ready = new SortedSet<string>(
            indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key), StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int order = 0;

        while (ready.Count > 0)
        {
            string id = ready.Min!;
            ready.Remove(id);
            visited.Add(id);
            byId[id].LoadOrder = order++;

            foreach (ModPackInfo dependent in active.Where(p =>
                         p.Manifest.Dependencies.Any(d => d.Id.Equals(id, StringComparison.OrdinalIgnoreCase))))
            {
                indegree[dependent.Id]--;
                if (indegree[dependent.Id] == 0) ready.Add(dependent.Id);
            }
        }

        foreach (ModPackInfo pack in active.Where(p => !visited.Contains(p.Id)))
        {
            pack.Status = ModPackStatus.CircularDependency;
            pack.Issues = [.. pack.Issues, "Обнаружена циклическая или неразрешимая зависимость."];
        }
    }

    /// <summary>Включает или выключает пак, сохраняя флаг в его manifest.json.</summary>
    public static bool SetModEnabled(string id, bool enabled, string? modsRootFolder = null)
    {
        if (string.IsNullOrWhiteSpace(id)) return false;
        ModPackInfo? pack = LoadCatalog(modsRootFolder).Packs
            .FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (pack is null || pack.Status == ModPackStatus.InvalidManifest) return false;

        string manifestPath = Path.Combine(pack.FolderPath, "manifest.json");
        try
        {
            ModManifest? manifest = ReadManifestFile(manifestPath);
            if (manifest is null) return false;
            manifest.Enabled = enabled;
            string tempPath = manifestPath + ".tmp";
            File.WriteAllText(tempPath, SerializeManifest(manifest));
            File.Move(tempPath, manifestPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }

    internal static ModManifest? ReadManifestFile(string path)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                return JsonSerializer.Deserialize<ModManifest>(File.ReadAllText(path), ManifestReadOptions);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 2) return null;
                Thread.Sleep(10); // короткая блокировка файла антивирусом — обычное дело на Windows
            }
            catch (JsonException)
            {
                return null;
            }
        }
        return null;
    }

    internal static string SerializeManifest(ModManifest manifest) =>
        JsonSerializer.Serialize(manifest, ManifestWriteOptions);
}
