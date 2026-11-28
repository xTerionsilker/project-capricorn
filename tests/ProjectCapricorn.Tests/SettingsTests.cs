using ProjectCapricorn.Models;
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
}
