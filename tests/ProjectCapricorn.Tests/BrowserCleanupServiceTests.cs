using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class BrowserCleanupServiceTests : IDisposable
{
    private readonly string _rootDir = Path.Combine(
        Path.GetTempPath(),
        "CapricornBrowserTests_" + Guid.NewGuid().ToString("N"));

    private readonly string _localAppData;
    private readonly string _appData;

    public BrowserCleanupServiceTests()
    {
        _localAppData = Path.Combine(_rootDir, "Local");
        _appData = Path.Combine(_rootDir, "Roaming");
        Directory.CreateDirectory(_localAppData);
        Directory.CreateDirectory(_appData);
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootDir))
        {
            Directory.Delete(_rootDir, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    public void DiscoverBrowserProfiles_FindsChromiumOperaAndGeckoProfiles()
    {
        string chromeDefault = Path.Combine(_localAppData, @"Google\Chrome\User Data\Default");
        string edgeProfile1 = Path.Combine(_localAppData, @"Microsoft\Edge\User Data\Profile 1");
        string operaProfile = Path.Combine(_appData, @"Opera Software\Opera Stable");
        string firefoxProfile = Path.Combine(_appData, @"Mozilla\Firefox\Profiles\abc.default-release");
        string firefoxCache = Path.Combine(_localAppData, @"Mozilla\Firefox\Profiles\abc.default-release");

        Directory.CreateDirectory(chromeDefault);
        Directory.CreateDirectory(edgeProfile1);
        Directory.CreateDirectory(operaProfile);
        Directory.CreateDirectory(firefoxProfile);
        Directory.CreateDirectory(firefoxCache);

        var profiles = BrowserCleanupService.DiscoverBrowserProfiles(_localAppData, _appData);

        Assert.Contains(profiles, p => p.BrowserName == "Google Chrome" && p.ProfilePath == chromeDefault && !p.IsGecko);
        Assert.Contains(profiles, p => p.BrowserName == "Microsoft Edge" && p.ProfilePath == edgeProfile1 && !p.IsGecko);
        Assert.Contains(profiles, p => p.BrowserName == "Opera" && p.ProfilePath == operaProfile && !p.IsGecko);
        Assert.Contains(profiles, p => p.BrowserName == "Mozilla Firefox" && p.ProfilePath == firefoxProfile && p.CacheProfilePath == firefoxCache && p.IsGecko);
    }

    [Fact]
    public void Clean_SelectiveTargets_DeletesOnlyRequestedArtifacts()
    {
        string chromeProfile = Path.Combine(_localAppData, @"Google\Chrome\User Data\Default");
        string cacheDir = Path.Combine(chromeProfile, "Cache");
        Directory.CreateDirectory(cacheDir);
        string cacheFile = Path.Combine(cacheDir, "data_0");
        string historyFile = Path.Combine(chromeProfile, "History");
        string webDataFile = Path.Combine(chromeProfile, "Web Data");
        string bookmarksFile = Path.Combine(chromeProfile, "Bookmarks");

        File.WriteAllBytes(cacheFile, new byte[128]);
        File.WriteAllBytes(historyFile, new byte[256]);
        File.WriteAllBytes(webDataFile, new byte[512]);
        File.WriteAllBytes(bookmarksFile, new byte[64]);

        var profiles = BrowserCleanupService.DiscoverBrowserProfiles(_localAppData, _appData);

        var cacheResult = BrowserCleanupService.Clean(BrowserCleanupTargets.Cache, profiles);
        Assert.False(Directory.Exists(cacheDir));
        Assert.True(File.Exists(historyFile));
        Assert.True(File.Exists(webDataFile));
        Assert.True(File.Exists(bookmarksFile));
        Assert.Equal(128, cacheResult.FreedBytes);

        var historyResult = BrowserCleanupService.Clean(BrowserCleanupTargets.History, profiles);
        Assert.False(File.Exists(historyFile));
        Assert.True(File.Exists(webDataFile));
        Assert.True(File.Exists(bookmarksFile));
        Assert.Equal(256, historyResult.FreedBytes);

        var autofillResult = BrowserCleanupService.Clean(BrowserCleanupTargets.Autofill, profiles);
        Assert.False(File.Exists(webDataFile));
        Assert.True(File.Exists(bookmarksFile));
        Assert.Equal(512, autofillResult.FreedBytes);
    }

    [Fact]
    public void Clean_AllTargets_CleansBothChromiumAndGeckoProfiles()
    {
        string edgeProfile = Path.Combine(_localAppData, @"Microsoft\Edge\User Data\Default");
        string edgeCache = Path.Combine(edgeProfile, "Code Cache");
        Directory.CreateDirectory(edgeCache);
        File.WriteAllBytes(Path.Combine(edgeCache, "js.bin"), new byte[100]);
        File.WriteAllBytes(Path.Combine(edgeProfile, "History"), new byte[200]);
        File.WriteAllBytes(Path.Combine(edgeProfile, "Web Data"), new byte[300]);

        string ffProfile = Path.Combine(_appData, @"Mozilla\Firefox\Profiles\xyz.default-release");
        string ffCacheRoot = Path.Combine(_localAppData, @"Mozilla\Firefox\Profiles\xyz.default-release");
        string ffCache2 = Path.Combine(ffCacheRoot, "cache2");
        Directory.CreateDirectory(ffProfile);
        Directory.CreateDirectory(ffCache2);
        File.WriteAllBytes(Path.Combine(ffCache2, "entry"), new byte[150]);
        File.WriteAllBytes(Path.Combine(ffProfile, "places.sqlite"), new byte[250]);
        File.WriteAllBytes(Path.Combine(ffProfile, "formhistory.sqlite"), new byte[350]);

        var profiles = BrowserCleanupService.DiscoverBrowserProfiles(_localAppData, _appData);
        var result = BrowserCleanupService.Clean(BrowserCleanupTargets.All, profiles);

        Assert.Equal(2, result.FoundBrowsers.Count);
        Assert.Contains("Microsoft Edge", result.FoundBrowsers);
        Assert.Contains("Mozilla Firefox", result.FoundBrowsers);
        Assert.Equal(6, result.DeletedFiles);
        Assert.Equal(1350, result.FreedBytes);
        Assert.False(Directory.Exists(edgeCache));
        Assert.False(Directory.Exists(ffCache2));
    }
}
