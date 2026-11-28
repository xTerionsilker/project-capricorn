using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class UpdateServiceTests
{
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
}
