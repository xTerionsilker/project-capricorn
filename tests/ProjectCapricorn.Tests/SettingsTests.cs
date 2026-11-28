using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SettingsTests
{
    [Fact]
    public void AppSettings_DefaultIdleTimeout_IsFiveSeconds()
    {
        var settings = new AppSettings();
        Assert.Equal(5, settings.IdleTimeoutSeconds);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public void SettingsWindow_AllowedTimeouts_ContainsExpectedValues(int timeout)
    {
        Assert.Contains(timeout, SettingsWindow.AllowedTimeouts);
    }

    [Fact]
    public void AppSettings_DefaultScreenGlitchLevel_IsOff()
    {
        var settings = new AppSettings();
        Assert.Equal(ScreenGlitchLevel.Off, settings.ScreenGlitchLevel);
    }

    [Fact]
    public void SettingsWindow_AllowedGlitchLevels_ContainsAllFiveLevelsInOrder()
    {
        ScreenGlitchLevel[] expected =
        [
            ScreenGlitchLevel.Off,
            ScreenGlitchLevel.Weak,
            ScreenGlitchLevel.Medium,
            ScreenGlitchLevel.Strong,
            ScreenGlitchLevel.Horrible
        ];
        Assert.Equal(expected, SettingsWindow.AllowedGlitchLevels);
        Assert.Equal(["Выкл", "Слабые", "Средние", "Сильные", "Ужасные"], SettingsWindow.GlitchLevelLabels);
    }

    [Fact]
    public void AppSettings_DefaultSpeechEngine_IsVosk()
    {
        var settings = new AppSettings();
        Assert.Equal(SpeechRecognitionEngine.Vosk, settings.SpeechEngine);
    }

    [Fact]
    public void SettingsWindow_AllowedSpeechEngines_ContainsAllThreeInOrder()
    {
        SpeechRecognitionEngine[] expected =
        [
            SpeechRecognitionEngine.Vosk,
            SpeechRecognitionEngine.Whisper,
            SpeechRecognitionEngine.Sherpa
        ];
        Assert.Equal(expected, SettingsWindow.AllowedSpeechEngines);
        Assert.Equal(["VOSK", "WHISPER", "SHERPA"], SettingsWindow.SpeechEngineLabels);
    }

    [Fact]
    public void AppSettings_DefaultDiscordRpcEnabled_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.DiscordRpcEnabled);
    }

    [Fact]
    public void DiscordRichPresenceService_BuildDetails_FormatsPlayingPausedAndIdle()
    {
        Assert.Equal("[IDLE] Ожидание команд", DiscordRichPresenceService.BuildDetails(null));

        var playing = new SpotifyTrackInfo("Daft Punk", "Veridis Quo", true, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(5));
        Assert.Equal("♫ Daft Punk — Veridis Quo", DiscordRichPresenceService.BuildDetails(playing));

        var paused = playing with { IsPlaying = false };
        Assert.Equal("⏸ Daft Punk — Veridis Quo", DiscordRichPresenceService.BuildDetails(paused));
    }

    [Fact]
    public void DiscordRichPresenceService_BuildDetails_TruncatesLongTrack()
    {
        string longTitle = new('A', 150);
        var track = new SpotifyTrackInfo("Artist", longTitle, true, TimeSpan.Zero, TimeSpan.Zero);
        string details = DiscordRichPresenceService.BuildDetails(track);

        Assert.Equal(128, details.Length);
        Assert.EndsWith("…", details);
    }

    [Theory]
    [InlineData(SpeechRecognitionEngine.Vosk, "Модель STT: VOSK")]
    [InlineData(SpeechRecognitionEngine.Whisper, "Модель STT: WHISPER")]
    [InlineData(SpeechRecognitionEngine.Sherpa, "Модель STT: SHERPA")]
    public void DiscordRichPresenceService_BuildState_FormatsEngine(SpeechRecognitionEngine engine, string expected)
    {
        Assert.Equal(expected, DiscordRichPresenceService.BuildState(engine));
    }
}
