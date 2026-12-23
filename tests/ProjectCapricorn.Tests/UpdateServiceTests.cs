using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class UpdateServiceTests
{
    [Fact]
    public async Task PrepareUpdateAsync_StagesArchiveAndHonorsCancellation()
    {
        var temp = System.IO.Directory.CreateTempSubdirectory();
        try
        {
            string zip = System.IO.Path.Combine(temp.FullName, "update.zip");
            using (var archive = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Create))
                archive.CreateEntry("sample.txt");

            var service = new UpdateService();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.PrepareUpdateAsync(zip, new CancellationToken(true)));
            await service.PrepareUpdateAsync(zip);
            Assert.True(System.IO.File.Exists(System.IO.Path.Combine(temp.FullName, "staging", "sample.txt")));
            Assert.True(System.IO.File.Exists(System.IO.Path.Combine(temp.FullName, "apply_update.ps1")));
        }
        finally { temp.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("0.2.0-alpha", "0.1.0-alpha", 1)]
    [InlineData("v0.2.0", "0.2.0-alpha", 1)]
    [InlineData("0.2.0-alpha", "0.2.0-alpha", 0)]
    [InlineData("0.1.0", "0.2.0-alpha", -1)]
    [InlineData("0.2.0-beta", "0.2.0-alpha", 1)]
    public void CompareVersions_FollowsSemVerOrdering(string a, string b, int expectedSign)
    {
        int cmp = UpdateService.CompareVersions(a, b);
        Assert.Equal(expectedSign, Math.Sign(cmp));
    }

    [Fact]
    public void ParseLatestUpdateFromJson_IgnoresDraftsAndSelectsHighestVersion()
    {
        const string json = """
        [
          {
            "tag_name": "v0.3.0-alpha",
            "draft": true,
            "body": "Draft notes",
            "assets": [{ "name": "ProjectCapricorn.zip", "browser_download_url": "https://example.com/draft.zip", "size": 100 }]
          },
          {
            "tag_name": "v0.2.1-alpha",
            "draft": false,
            "body": "Bug fixes",
            "assets": [{ "name": "ProjectCapricorn.zip", "browser_download_url": "https://example.com/0.2.1.zip", "size": 2048 }]
          },
          {
            "tag_name": "v0.1.0-alpha",
            "draft": false,
            "body": "Old",
            "assets": [{ "name": "ProjectCapricorn.zip", "browser_download_url": "https://example.com/0.1.0.zip", "size": 1024 }]
          }
        ]
        """;

        var update = UpdateService.ParseLatestUpdateFromJson(json, "0.2.0-alpha", null, ignoreSkipped: false);

        Assert.NotNull(update);
        Assert.Equal("0.2.1-alpha", update.Version);
        Assert.Equal("https://example.com/0.2.1.zip", update.DownloadUrl);
        Assert.Equal("Bug fixes", update.ReleaseNotes);
        Assert.Equal(2048, update.FileSizeBytes);
    }

    [Fact]
    public void ParseLatestUpdateFromJson_RespectsSkippedVersionUnlessIgnored()
    {
        const string json = """
        [
          {
            "tag_name": "v0.3.0-alpha",
            "draft": false,
            "body": "New",
            "assets": [{ "name": "ProjectCapricorn.zip", "browser_download_url": "https://example.com/0.3.0.zip", "size": 500 }]
          }
        ]
        """;

        Assert.Null(UpdateService.ParseLatestUpdateFromJson(json, "0.2.0-alpha", "0.3.0-alpha", ignoreSkipped: false));
        Assert.NotNull(UpdateService.ParseLatestUpdateFromJson(json, "0.2.0-alpha", "0.3.0-alpha", ignoreSkipped: true));
    }

    [Fact]
    public void ShouldAutoCheck_RespectsToggleAndInterval()
    {
        var now = new DateTime(2026, 11, 28, 18, 0, 0, DateTimeKind.Utc);
        var settings = new AppSettings { AutoCheckUpdates = false };
        Assert.False(UpdateService.ShouldAutoCheck(settings, now));

        settings.AutoCheckUpdates = true;
        settings.LastUpdateCheckUtc = now.AddHours(-6);
        Assert.False(UpdateService.ShouldAutoCheck(settings, now));

        settings.LastUpdateCheckUtc = now.AddHours(-13);
        Assert.True(UpdateService.ShouldAutoCheck(settings, now));
    }

    [Fact]
    public void ParseReleaseHistoryFromJson_ParsesReleasesSkipsDraftsAndMarksCurrent()
    {
        const string json = """
        [
          {
            "tag_name": "v0.9.0-alpha",
            "name": "Capricorn v0.9.0-alpha",
            "draft": false,
            "prerelease": true,
            "published_at": "2026-11-29T12:00:00Z",
            "body": "## Новое\n- Вкладка версий"
          },
          {
            "tag_name": "v0.9.1-alpha",
            "name": "Draft release",
            "draft": true,
            "prerelease": true,
            "published_at": "2026-11-30T12:00:00Z",
            "body": "Should be skipped"
          },
          {
            "tag_name": "v0.8.0-alpha",
            "name": "",
            "draft": false,
            "prerelease": false,
            "published_at": "2026-11-20T10:00:00Z",
            "body": ""
          }
        ]
        """;

        var history = UpdateService.ParseReleaseHistoryFromJson(json, "0.9.0-alpha");

        Assert.Equal(2, history.Count);
        Assert.Equal("v0.9.0-alpha", history[0].TagName);
        Assert.Equal("Capricorn v0.9.0-alpha", history[0].Title);
        Assert.True(history[0].IsPrerelease);
        Assert.True(history[0].IsCurrent);
        Assert.False(string.IsNullOrWhiteSpace(history[0].PublishedDateText));
        Assert.Contains("Вкладка версий", history[0].ReleaseNotes);

        Assert.Equal("v0.8.0-alpha", history[1].TagName);
        Assert.Equal("v0.8.0-alpha", history[1].Title);
        Assert.False(history[1].IsPrerelease);
        Assert.False(history[1].IsCurrent);
        Assert.Equal(string.Empty, history[1].ReleaseNotes);
    }

    [Fact]
    public void ParseReleaseHistoryFromJson_NonArrayJson_ReturnsEmpty()
    {
        Assert.Empty(UpdateService.ParseReleaseHistoryFromJson("{}"));
    }
}
