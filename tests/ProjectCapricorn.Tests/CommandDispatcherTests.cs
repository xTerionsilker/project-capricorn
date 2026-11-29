using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CommandDispatcherTests
{
    [Theory]
    [InlineData("гугл погода в москве", "https://www.google.com/search?q=%D0%BF%D0%BE%D0%B3%D0%BE%D0%B4%D0%B0%20%D0%B2%20%D0%BC%D0%BE%D1%81%D0%BA%D0%B2%D0%B5")]
    [InlineData("загугли C# 13", "https://www.google.com/search?q=C%23%2013")]
    [InlineData("погугли котики", "https://www.google.com/search?q=%D0%BA%D0%BE%D1%82%D0%B8%D0%BA%D0%B8")]
    [InlineData("найди в гугле рецепт", "https://www.google.com/search?q=%D1%80%D0%B5%D1%86%D0%B5%D0%BF%D1%82")]
    [InlineData("найди в google dotnet", "https://www.google.com/search?q=dotnet")]
    [InlineData("поиск в гугле новости", "https://www.google.com/search?q=%D0%BD%D0%BE%D0%B2%D0%BE%D1%81%D1%82%D0%B8")]
    [InlineData("Google WPF", "https://www.google.com/search?q=WPF")]
    public void Execute_GoogleCommandWithAliases_OpensEncodedGoogleSearchUrl(string input, string expectedUrl)
    {
        string? openedUrl = null;
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            sound: null,
            openUrl: url => openedUrl = url);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedUrl, openedUrl);
    }

    [Theory]
    [InlineData("гугл   ")]
    [InlineData("неизвестная команда")]
    [InlineData("")]
    public void Execute_EmptyGoogleQueryOrUnknownCommand_ReturnsFalseWithoutOpeningBrowser(string input)
    {
        string? openedUrl = null;
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            sound: null,
            openUrl: url => openedUrl = url);

        bool result = dispatcher.Execute(input);

        Assert.False(result);
        Assert.Null(openedUrl);
    }

    [Theory]
    [InlineData("обновление")]
    [InlineData("Обнови")]
    [InlineData("проверь обновления")]
    [InlineData("update")]
    public void Execute_UpdateCommandWithAliases_InvokesCheckUpdatesAndReturnsTrue(string input)
    {
        bool invoked = false;
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            sound: null,
            checkUpdates: () =>
            {
                invoked = true;
                return Task.FromResult("Установлена последняя версия");
            });

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.True(invoked);
    }

    [Theory]
    [InlineData("реестр")]
    [InlineData("проверь реестр")]
    [InlineData("registry")]
    [InlineData("отчистить")]
    [InlineData("очистить")]
    [InlineData("cleanup")]
    public void Execute_SystemMaintenanceCommands_ReturnTrue(string input)
    {
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            sound: null);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
    }

    [Fact]
    public void Execute_VolumeCommands_UpdateFakeVolumeService()
    {
        var fakeVolume = new FakeVolumeService { Volume = 40 };
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            volume: fakeVolume);

        Assert.True(dispatcher.Execute("замутить"));
        Assert.True(fakeVolume.Muted);

        Assert.True(dispatcher.Execute("размутить"));
        Assert.False(fakeVolume.Muted);

        Assert.True(dispatcher.Execute("громкость 75"));
        Assert.Equal(75, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("больше на 10"));
        Assert.Equal(85, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("меньше на двадцать"));
        Assert.Equal(65, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("громче"));
        Assert.Equal(75, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("тише"));
        Assert.Equal(65, fakeVolume.Volume);
    }

    [Fact]
    public void Execute_PowerCommands_InvokeFakePowerServiceAndRejectInvalidArg()
    {
        var fakePower = new FakePowerService();
        var dispatcher = new CommandDispatcher(
            new SpotifyMediaService(),
            new SpeechBubbleService(),
            power: fakePower);

        Assert.True(dispatcher.Execute("питание Выключить"));
        Assert.Equal("shutdown", fakePower.LastAction);

        Assert.True(dispatcher.Execute("питание Перезагрузить"));
        Assert.Equal("restart", fakePower.LastAction);

        Assert.True(dispatcher.Execute("питание Блокировать"));
        Assert.Equal("lock", fakePower.LastAction);

        Assert.False(dispatcher.Execute("питание неизвестно"));
    }

    [Theory]
    [InlineData("Spotify.exe", ProjectCapricorn.Models.MusicProvider.Spotify, true)]
    [InlineData("chrome.exe", ProjectCapricorn.Models.MusicProvider.Spotify, false)]
    [InlineData("chrome.exe", ProjectCapricorn.Models.MusicProvider.YouTubeMusic, true)]
    [InlineData("msedge.exe", ProjectCapricorn.Models.MusicProvider.YouTubeMusic, true)]
    [InlineData("Chrome._crx_cinhimbnkkaeohfgghhklpknlkffjgod", ProjectCapricorn.Models.MusicProvider.YouTubeMusic, true)]
    [InlineData("Spotify.exe", ProjectCapricorn.Models.MusicProvider.YouTubeMusic, false)]
    [InlineData(null, ProjectCapricorn.Models.MusicProvider.YouTubeMusic, false)]
    public void SpotifyMediaService_IsSessionForProvider_MatchesExpectedSessions(
        string? appId,
        ProjectCapricorn.Models.MusicProvider provider,
        bool expected)
    {
        Assert.Equal(expected, SpotifyMediaService.IsSessionForProvider(appId, provider));
    }

    [Theory]
    [InlineData(ProjectCapricorn.Models.MusicProvider.Spotify, "найди трек Daft Punk", "spotify:search:daft%20punk")]
    [InlineData(ProjectCapricorn.Models.MusicProvider.YouTubeMusic, "найди трек Daft Punk", "https://music.youtube.com/search?q=daft%20punk")]
    public void Execute_MusicSearchCommand_UsesSelectedMusicProvider(
        ProjectCapricorn.Models.MusicProvider provider,
        string input,
        string expectedUri)
    {
        string? openedUri = null;
        var mediaService = new SpotifyMediaService(uri => openedUri = uri) { Provider = provider };
        var dispatcher = new CommandDispatcher(mediaService, new SpeechBubbleService());

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedUri, openedUri);
    }

    [Fact]
    public void HelpWindow_GetCategories_ContainsCategorizedCommandsWithAliasesAndDescriptions()
    {
        var categories = ProjectCapricorn.Views.HelpWindow.GetCategories();

        Assert.Equal(5, categories.Count);
        foreach (var category in categories)
        {
            Assert.False(string.IsNullOrWhiteSpace(category.Title));
            Assert.NotEmpty(category.Commands);
            foreach (var cmd in category.Commands)
            {
                Assert.False(string.IsNullOrWhiteSpace(cmd.Name));
                Assert.False(string.IsNullOrWhiteSpace(cmd.Aliases));
                Assert.False(string.IsNullOrWhiteSpace(cmd.Description));
            }
        }
    }

    private sealed class FakeVolumeService : ISystemVolumeService
    {
        public int Volume { get; set; }
        public bool Muted { get; set; }

        public int GetVolumePercent() => Volume;
        public bool IsMuted() => Muted;
        public void SetMute(bool mute) => Muted = mute;
        public int SetVolume(int percent) => Volume = Math.Clamp(percent, 0, 100);
        public int ChangeVolume(int deltaPercent) => Volume = Math.Clamp(Volume + deltaPercent, 0, 100);
    }

    private sealed class FakePowerService : ISystemPowerService
    {
        public string? LastAction { get; private set; }
        public void Shutdown() => LastAction = "shutdown";
        public void Restart() => LastAction = "restart";
        public bool Lock() { LastAction = "lock"; return true; }
    }
}
