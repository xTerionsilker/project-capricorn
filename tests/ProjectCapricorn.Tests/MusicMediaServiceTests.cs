using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class MusicMediaServiceTests
{
    // Play/Pause/Next/Prev идут через инжектированный sendCommand: настоящий путь (WM_APPCOMMAND медиа-клавиша)
    // в тестах не вызывается, поэтому пауза живого Spotify не переключается.
    [Fact]
    public void PlayAndPause_SendPlayPauseAppCommand()
    {
        var sent = new List<(int AppCommand, byte Vk)>();
        var service = new MusicMediaService(sendCommand: (appCommand, vk) => sent.Add((appCommand, vk)));

        service.Play();
        service.Pause();

        Assert.Equal([(14, (byte)0xB3), (14, (byte)0xB3)], sent);
    }

    [Fact]
    public void NextAndPreviousTrack_SendMediaAppCommands()
    {
        var sent = new List<(int AppCommand, byte Vk)>();
        var service = new MusicMediaService(sendCommand: (appCommand, vk) => sent.Add((appCommand, vk)));

        service.NextTrack();
        service.PreviousTrack();

        Assert.Equal([(11, (byte)0xB0), (12, (byte)0xB1)], sent);
    }

    [Fact]
    public void SearchAndPlay_WithOpenUriCallback_OpensBuiltSpotifyUri()
    {
        string? openedUri = null;
        var service = new MusicMediaService(uri => openedUri = uri)
        {
            Provider = MusicProvider.Spotify
        };

        bool result = service.SearchAndPlay("Daft Punk");

        Assert.True(result);
        Assert.Equal("spotify:search:Daft%20Punk", openedUri);
    }

    [Fact]
    public void SearchAndPlay_EmptyQuery_ReturnsFalseWithoutCallback()
    {
        bool called = false;
        var service = new MusicMediaService(_ => called = true);

        Assert.False(service.SearchAndPlay("  "));
        Assert.False(called);
    }
}
