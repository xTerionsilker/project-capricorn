using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class WakeWordDetectorTests
{
    [Theory]
    [InlineData("капри пауза", "пауза")]
    [InlineData("капри, пауза", "пауза")]
    [InlineData("эй капри следующий трек", "следующий трек")]
    [InlineData("каприкорн следующий трек", "следующий трек")]
    [InlineData("Capri play", "play")]
    [InlineData("КАПРИКОРН найди трек metallica", "найди трек metallica")]
    [InlineData("любимая пауза", "пауза")]
    [InlineData("милая играй", "играй")]
    [InlineData("эй любимая следующий трек", "следующий трек")]
    public void ProcessInput_DirectCommandWithWakeWord_ReturnsExtractedCommand(string input, string expectedCommand)
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput(input, out string? command, out bool isWakeTriggered);

        Assert.True(processed);
        Assert.False(isWakeTriggered);
        Assert.Equal(expectedCommand, command);
        Assert.False(detector.IsInActiveWindow);
    }

    [Theory]
    [InlineData("капри")]
    [InlineData("каприкорн")]
    [InlineData("Capri")]
    [InlineData("CAPRICORN")]
    [InlineData("любимая")]
    [InlineData("милая")]
    public void ProcessInput_WakeWordOnly_ActivatesListeningWindow(string wakeWord)
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput(wakeWord, out string? command, out bool isWakeTriggered);

        Assert.True(processed);
        Assert.True(isWakeTriggered);
        Assert.Null(command);
        Assert.True(detector.IsInActiveWindow);
    }

    [Fact]
    public void ProcessInput_CommandInsideActiveWindow_ExecutesWithoutWakeWord()
    {
        var detector = new WakeWordDetector();

        detector.ProcessInput("капри", out _, out _);
        bool processed = detector.ProcessInput("пауза", out string? command, out bool isWakeTriggered);

        Assert.True(processed);
        Assert.False(isWakeTriggered);
        Assert.Equal("пауза", command);
        Assert.False(detector.IsInActiveWindow);
    }

    [Theory]
    [InlineData("привет как дела")]
    [InlineData("случайный разговор в дискорде")]
    [InlineData("")]
    [InlineData("   ")]
    public void ProcessInput_UnrelatedTextOutsideActiveWindow_IsIgnored(string input)
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput(input, out string? command, out bool isWakeTriggered);

        Assert.False(processed);
        Assert.Null(command);
        Assert.False(isWakeTriggered);
    }

    [Theory]
    [InlineData("кабри пауза", "пауза")]
    [InlineData("кап ри пауза", "пауза")]
    [InlineData("каприпауза", "пауза")]
    [InlineData("каприкорнпауза", "пауза")]
    [InlineData("эй кабри играй", "играй")]
    [InlineData("слушай кап ри следующий трек", "следующий трек")]
    public void ProcessInput_FuzzyWakeWord_ReturnsExtractedCommand(string input, string expectedCommand)
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput(input, out string? command, out bool isWakeTriggered);

        Assert.True(processed);
        Assert.False(isWakeTriggered);
        Assert.Equal(expectedCommand, command);
    }

    [Fact]
    public void ProcessInput_FuzzyWakeWordOnly_ActivatesListeningWindow()
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput("кабри", out string? command, out bool isWakeTriggered);

        Assert.True(processed);
        Assert.True(isWakeTriggered);
        Assert.Null(command);
        Assert.True(detector.IsInActiveWindow);
    }

    [Fact]
    public void ProcessInput_FuzzyWakeWordDisabled_RequiresExactWakeWord()
    {
        var detector = new WakeWordDetector { FuzzyEnabled = false };

        Assert.False(detector.ProcessInput("кабри пауза", out _, out _));
        Assert.True(detector.ProcessInput("капри пауза", out string? command, out _));
        Assert.Equal("пауза", command);
    }

    [Fact]
    public void ProcessInput_WakeLikeWordAfterOrdinaryWords_IsIgnored()
    {
        var detector = new WakeWordDetector();

        bool processed = detector.ProcessInput("принц капризный характер", out string? command, out bool isWakeTriggered);

        Assert.False(processed);
        Assert.Null(command);
        Assert.False(isWakeTriggered);
    }
}
