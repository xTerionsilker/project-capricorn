using System.IO;

namespace ProjectCapricorn.Services;

[Flags]
public enum BrowserCleanupTargets
{
    None = 0,
    Cache = 1,
    History = 2,
    Autofill = 4,
    All = Cache | History | Autofill
}

public sealed record BrowserProfileTarget(
    string BrowserName,
    string ProfilePath,
    string? CacheProfilePath,
    bool IsGecko);

public sealed record BrowserCleanupResult(
    BrowserCleanupTargets Targets,
    int DeletedFiles,
    int DeletedDirectories,
    int SkippedEntries,
    long FreedBytes,
    IReadOnlyList<string> FoundBrowsers);

public interface IBrowserCleanupService
{
    Task<BrowserCleanupResult> CleanAsync(BrowserCleanupTargets targets);
}

public sealed class BrowserCleanupService : IBrowserCleanupService
{
    private static readonly (string Name, string RelativeUserDataPath)[] ChromiumUserDataBrowsers =
    [
        ("Google Chrome", @"Google\Chrome\User Data"),
        ("Google Chrome Beta", @"Google\Chrome Beta\User Data"),
        ("Google Chrome Dev", @"Google\Chrome Dev\User Data"),
        ("Google Chrome Canary", @"Google\Chrome SxS\User Data"),
        ("Microsoft Edge", @"Microsoft\Edge\User Data"),
        ("Microsoft Edge Beta", @"Microsoft\Edge Beta\User Data"),
        ("Microsoft Edge Dev", @"Microsoft\Edge Dev\User Data"),
        ("Brave", @"BraveSoftware\Brave-Browser\User Data"),
        ("Vivaldi", @"Vivaldi\User Data"),
        ("Yandex Browser", @"Yandex\YandexBrowser\User Data"),
        ("Chromium", @"Chromium\User Data"),
        ("Arc", @"Arc\User Data")
    ];

    private static readonly (string Name, string RelativePath)[] OperaBrowsers =
    [
        ("Opera", @"Opera Software\Opera Stable"),
        ("Opera GX", @"Opera Software\Opera GX Stable")
    ];

    private static readonly (string Name, string RelativeProfilesPath)[] GeckoBrowsers =
    [
        ("Mozilla Firefox", @"Mozilla\Firefox\Profiles"),
        ("LibreWolf", @"LibreWolf\Profiles"),
        ("Waterfox", @"Waterfox\Profiles"),
        ("Floorp", @"Floorp\Profiles")
    ];

    private static readonly string[] ChromiumCacheDirs =
    [
        "Cache",
        "Code Cache",
        "GPUCache",
        "DawnCache",
        "DawnGraphiteCache",
        "DawnWebGPUCache",
        "ShaderCache",
        "GrShaderCache",
        "GraphiteDawnCache",
        "Media Cache",
        @"Service Worker\CacheStorage",
        @"Service Worker\ScriptCache"
    ];

    private static readonly string[] ChromiumHistoryFiles =
    [
        "History",
        "History-journal",
        "History-wal",
        "History-shm",
        "Visited Links",
        "Top Sites",
        "Top Sites-journal",
        "Shortcuts",
        "Shortcuts-journal",
        "Network Action Predictor",
        "Network Action Predictor-journal",
        "Media History",
        "Media History-journal"
    ];

    private static readonly string[] ChromiumAutofillFiles =
    [
        "Web Data",
        "Web Data-journal",
        "Web Data-wal",
        "Web Data-shm"
    ];

    private static readonly string[] ChromiumAutofillDirs =
    [
        "AutofillStrikeDatabase",
        "AutofillAiModelCache"
    ];

    private static readonly string[] GeckoCacheDirs =
    [
        "cache2",
        "startupCache",
        "jumpListCache",
        "OfflineCache",
        "shader-cache",
        "thumbnails"
    ];

    private static readonly string[] GeckoHistoryFiles =
    [
        "places.sqlite",
        "places.sqlite-wal",
        "places.sqlite-shm",
        "favicons.sqlite",
        "favicons.sqlite-wal",
        "favicons.sqlite-shm"
    ];

    private static readonly string[] GeckoAutofillFiles =
    [
        "formhistory.sqlite",
        "formhistory.sqlite-wal",
        "formhistory.sqlite-shm",
        "autofill-profiles.json"
    ];

    public Task<BrowserCleanupResult> CleanAsync(BrowserCleanupTargets targets)
    {
        return Task.Run(() =>
        {
            var profiles = DiscoverBrowserProfiles();
            return Clean(targets, profiles);
        });
    }

    public static IReadOnlyList<BrowserProfileTarget> DiscoverBrowserProfiles(
        string? localAppData = null,
        string? appData = null)
    {
        localAppData ??= Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        appData ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        var targets = new List<BrowserProfileTarget>();

        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            foreach (var (name, relPath) in ChromiumUserDataBrowsers)
            {
                string userDataPath = Path.Combine(localAppData, relPath);
                if (!Directory.Exists(userDataPath)) continue;

                AddChromiumProfiles(name, userDataPath, targets);
            }
        }

        foreach (var (name, relPath) in OperaBrowsers)
        {
            string? profileDir = string.IsNullOrWhiteSpace(appData) ? null : Path.Combine(appData, relPath);
            string? cacheDir = string.IsNullOrWhiteSpace(localAppData) ? null : Path.Combine(localAppData, relPath);
            bool hasProfile = profileDir != null && Directory.Exists(profileDir);
            bool hasCache = cacheDir != null && Directory.Exists(cacheDir);
            if (!hasProfile && !hasCache) continue;

            targets.Add(new BrowserProfileTarget(
                name,
                hasProfile ? profileDir! : cacheDir!,
                hasCache ? cacheDir : null,
                IsGecko: false));
        }

        foreach (var (name, relPath) in GeckoBrowsers)
        {
            string? profilesRoot = string.IsNullOrWhiteSpace(appData) ? null : Path.Combine(appData, relPath);
            string? cacheRoot = string.IsNullOrWhiteSpace(localAppData) ? null : Path.Combine(localAppData, relPath);
            AddGeckoProfiles(name, profilesRoot, cacheRoot, targets);
        }

        return targets;
    }

    private static void AddChromiumProfiles(string browserName, string userDataPath, List<BrowserProfileTarget> targets)
    {
        IEnumerable<string> subDirs;
        try
        {
            subDirs = Directory.EnumerateDirectories(userDataPath);
        }
        catch
        {
            return;
        }

        bool foundProfile = false;
        foreach (string dir in subDirs)
        {
            string folderName = Path.GetFileName(dir);
            if (!IsChromiumProfileFolder(folderName)) continue;

            foundProfile = true;
            targets.Add(new BrowserProfileTarget(browserName, dir, dir, IsGecko: false));
        }

        if (!foundProfile)
        {
            targets.Add(new BrowserProfileTarget(browserName, userDataPath, userDataPath, IsGecko: false));
        }
    }

    private static bool IsChromiumProfileFolder(string folderName) =>
        folderName.Equals("Default", StringComparison.OrdinalIgnoreCase)
        || folderName.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase)
        || folderName.Equals("System Profile", StringComparison.OrdinalIgnoreCase)
        || folderName.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase);

    private static void AddGeckoProfiles(
        string browserName,
        string? profilesRoot,
        string? cacheRoot,
        List<BrowserProfileTarget> targets)
    {
        var seenProfileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (profilesRoot != null && Directory.Exists(profilesRoot))
        {
            foreach (string dir in SafeEnumerateDirectories(profilesRoot))
            {
                string name = Path.GetFileName(dir);
                seenProfileNames.Add(name);
                string? cacheDir = cacheRoot == null ? null : Path.Combine(cacheRoot, name);
                targets.Add(new BrowserProfileTarget(
                    browserName,
                    dir,
                    cacheDir != null && Directory.Exists(cacheDir) ? cacheDir : null,
                    IsGecko: true));
            }
        }

        if (cacheRoot != null && Directory.Exists(cacheRoot))
        {
            foreach (string cacheDir in SafeEnumerateDirectories(cacheRoot))
            {
                string name = Path.GetFileName(cacheDir);
                if (!seenProfileNames.Add(name)) continue;

                targets.Add(new BrowserProfileTarget(
                    browserName,
                    cacheDir,
                    cacheDir,
                    IsGecko: true));
            }
        }
    }

    public static BrowserCleanupResult Clean(
        BrowserCleanupTargets targets,
        IReadOnlyList<BrowserProfileTarget> profiles)
    {
        int deletedFiles = 0;
        int deletedDirs = 0;
        int skipped = 0;
        long freedBytes = 0;
        var foundBrowsers = new List<string>();
        var seenBrowsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (targets == BrowserCleanupTargets.None)
        {
            return new BrowserCleanupResult(targets, 0, 0, 0, 0, foundBrowsers);
        }

        foreach (var profile in profiles)
        {
            if (seenBrowsers.Add(profile.BrowserName))
            {
                foundBrowsers.Add(profile.BrowserName);
            }

            if (profile.IsGecko)
            {
                CleanGeckoProfile(profile, targets, ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
            }
            else
            {
                CleanChromiumProfile(profile, targets, ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
            }
        }

        return new BrowserCleanupResult(targets, deletedFiles, deletedDirs, skipped, freedBytes, foundBrowsers);
    }

    private static void CleanChromiumProfile(
        BrowserProfileTarget profile,
        BrowserCleanupTargets targets,
        ref int deletedFiles,
        ref int deletedDirs,
        ref int skipped,
        ref long freedBytes)
    {
        if (targets.HasFlag(BrowserCleanupTargets.Cache) && profile.CacheProfilePath != null)
        {
            foreach (string relDir in ChromiumCacheDirs)
            {
                DeleteDirectoryIfPresent(Path.Combine(profile.CacheProfilePath, relDir), ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
            }
        }

        if (targets.HasFlag(BrowserCleanupTargets.History))
        {
            foreach (string relFile in ChromiumHistoryFiles)
            {
                DeleteFileIfPresent(Path.Combine(profile.ProfilePath, relFile), ref deletedFiles, ref skipped, ref freedBytes);
            }
        }

        if (targets.HasFlag(BrowserCleanupTargets.Autofill))
        {
            foreach (string relFile in ChromiumAutofillFiles)
            {
                DeleteFileIfPresent(Path.Combine(profile.ProfilePath, relFile), ref deletedFiles, ref skipped, ref freedBytes);
            }

            foreach (string relDir in ChromiumAutofillDirs)
            {
                DeleteDirectoryIfPresent(Path.Combine(profile.ProfilePath, relDir), ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
            }
        }
    }

    private static void CleanGeckoProfile(
        BrowserProfileTarget profile,
        BrowserCleanupTargets targets,
        ref int deletedFiles,
        ref int deletedDirs,
        ref int skipped,
        ref long freedBytes)
    {
        if (targets.HasFlag(BrowserCleanupTargets.Cache) && profile.CacheProfilePath != null)
        {
            foreach (string relDir in GeckoCacheDirs)
            {
                DeleteDirectoryIfPresent(Path.Combine(profile.CacheProfilePath, relDir), ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
            }
        }

        if (targets.HasFlag(BrowserCleanupTargets.History))
        {
            foreach (string relFile in GeckoHistoryFiles)
            {
                DeleteFileIfPresent(Path.Combine(profile.ProfilePath, relFile), ref deletedFiles, ref skipped, ref freedBytes);
            }
        }

        if (targets.HasFlag(BrowserCleanupTargets.Autofill))
        {
            foreach (string relFile in GeckoAutofillFiles)
            {
                DeleteFileIfPresent(Path.Combine(profile.ProfilePath, relFile), ref deletedFiles, ref skipped, ref freedBytes);
            }
        }
    }

    private static void DeleteFileIfPresent(
        string filePath,
        ref int deletedFiles,
        ref int skipped,
        ref long freedBytes)
    {
        if (!File.Exists(filePath)) return;

        try
        {
            var info = new FileInfo(filePath);
            long size = info.Length;
            if (info.IsReadOnly) info.IsReadOnly = false;
            File.Delete(filePath);
            deletedFiles++;
            freedBytes += size;
        }
        catch
        {
            skipped++;
        }
    }

    private static void DeleteDirectoryIfPresent(
        string directoryPath,
        ref int deletedFiles,
        ref int deletedDirs,
        ref int skipped,
        ref long freedBytes)
    {
        if (!Directory.Exists(directoryPath)) return;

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
            DeleteFileIfPresent(file, ref deletedFiles, ref skipped, ref freedBytes);
        }

        foreach (string subDir in SafeEnumerateDirectories(directoryPath))
        {
            DeleteDirectoryIfPresent(subDir, ref deletedFiles, ref deletedDirs, ref skipped, ref freedBytes);
        }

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

    private static IEnumerable<string> SafeEnumerateDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path);
        }
        catch
        {
            return [];
        }
    }
}
