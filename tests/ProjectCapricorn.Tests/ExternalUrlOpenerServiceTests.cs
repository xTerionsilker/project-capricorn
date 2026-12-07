using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ExternalUrlOpenerServiceTests
{
    [Theory]
    [InlineData("https://example.com/page?q=1")]
    [InlineData("http://example.com")]
    public void IsAllowedHttpUrl_HttpAndHttps_ReturnsTrue(string url) =>
        Assert.True(ExternalUrlOpenerService.IsAllowedHttpUrl(url));

    [Theory]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("ms-settings:")]
    [InlineData("spotify:search:query")]
    [InlineData("/relative/path")]
    [InlineData("")]
    [InlineData(null)]
    public void IsAllowedHttpUrl_NonHttpSchemesAndInvalid_ReturnsFalse(string? url) =>
        Assert.False(ExternalUrlOpenerService.IsAllowedHttpUrl(url));

    [Theory]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("javascript:alert(1)")]
    public void Open_DisallowedUrl_ThrowsWithoutLaunching(string url)
    {
        var opener = new ExternalUrlOpenerService();

        Assert.Throws<ArgumentException>(() => opener.Open(url));
    }
}
