using System;
using System.Collections.Generic;
using System.IO;

namespace ProjectCapricorn.Services;

public readonly record struct SpriteAssetSource(string? FilePath, string? BuiltInRelativeUri)
{
    public bool IsModFile => !string.IsNullOrEmpty(FilePath);
}

public static class ModAssetService
{
    private static readonly HashSet<string> SupportedSpriteExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif"
    };

    public static string DefaultModsRootFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ProjectCapricorn",
        "mods");

    public static string DefaultSpritesFolder => Path.Combine(DefaultModsRootFolder, "sprites");
    public static string DefaultSoundsFolder => Path.Combine(DefaultModsRootFolder, "sounds");

    public static void EnsureModDirectoriesExist(string? modsRootFolder = null)
    {
        string root = string.IsNullOrWhiteSpace(modsRootFolder) ? DefaultModsRootFolder : modsRootFolder;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "sprites"));
            Directory.CreateDirectory(Path.Combine(root, "sounds"));
        }
        catch
        {
            // Игнорируем ошибки создания папок (например, при отсутствии прав), чтобы не блокировать запуск.
        }
    }

    public static IReadOnlyList<SpriteAssetSource> ResolveCharacterSprites(
        IReadOnlyList<string> builtInRelativeUris,
        string? spritesFolder = null)
    {
        string folder = string.IsNullOrWhiteSpace(spritesFolder) ? DefaultSpritesFolder : spritesFolder;
        var modFilesByKey = CollectFilesByStem(folder, SupportedSpriteExtensions);

        var result = new List<SpriteAssetSource>(builtInRelativeUris.Count + modFilesByKey.Count);
        var consumedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string relativeUri in builtInRelativeUris)
        {
            string stem = Path.GetFileNameWithoutExtension(relativeUri);
            if (modFilesByKey.TryGetValue(stem, out string? modPath))
            {
                consumedKeys.Add(stem);
                result.Add(new SpriteAssetSource(modPath, relativeUri));
            }
            else
            {
                result.Add(new SpriteAssetSource(null, relativeUri));
            }
        }

        var extraPaths = new List<string>();
        foreach (var pair in modFilesByKey)
        {
            if (!consumedKeys.Contains(pair.Key))
            {
                extraPaths.Add(pair.Value);
            }
        }
        extraPaths.Sort(StringComparer.OrdinalIgnoreCase);

        foreach (string extraPath in extraPaths)
        {
            result.Add(new SpriteAssetSource(extraPath, null));
        }

        return result;
    }

    private static Dictionary<string, string> CollectFilesByStem(string folder, HashSet<string> allowedExtensions)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder)) return map;

        try
        {
            string[] files = Directory.GetFiles(folder);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string ext = Path.GetExtension(file);
                if (!allowedExtensions.Contains(ext)) continue;

                string stem = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrWhiteSpace(stem)) continue;

                map.TryAdd(stem, file);
            }
        }
        catch
        {
            // При ошибке чтения каталога модов возвращаем то, что успели собрать.
        }

        return map;
    }
}
