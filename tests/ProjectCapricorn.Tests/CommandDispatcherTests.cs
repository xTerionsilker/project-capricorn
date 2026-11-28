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
}
