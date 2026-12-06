using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Tests;

public class SpeechSynthesisServiceTests
{
    private static readonly IReadOnlyList<SpeechVoiceInfo> Voices =
    [
        new("pavel", "Microsoft Pavel Online (Natural)", "ru-RU", IsFemale: false, IsNatural: true),
        new("irina", "Microsoft Irina (ru-RU)", "ru-RU", IsFemale: true, IsNatural: false),
        new("zira", "Microsoft Zira", "en-US", IsFemale: true, IsNatural: false)
    ];

    [Fact]
    public void PreferredVoiceId_PrefersRussianFemaleOverMaleNatural() =>
        Assert.Equal("irina", Voices.PreferredVoiceId());

    [Theory]
    [InlineData(SpeechTone.Normal, "rate='+25%'", "pitch='medium'", "volume='85'")]
    [InlineData(SpeechTone.Whisper, "rate='+5%'", "pitch='x-low'", "volume='45'")]
    [InlineData(SpeechTone.Angry, "rate='+50%'", "pitch='high'", "volume='85'")]
    public void BuildSsml_AppliesTone(SpeechTone tone, string rate, string pitch, string volume)
    {
        string ssml = SpeechSynthesisService.BuildSsml("Привет <капри>", tone);

        Assert.Contains(rate, ssml);
        Assert.Contains(pitch, ssml);
        Assert.Contains(volume, ssml);
        Assert.Contains("&lt;капри&gt;", ssml);
        Assert.Contains("xml:lang='ru-RU'", ssml);
    }

    [Theory]
    [InlineData(100, "rate='+0%'")]
    [InlineData(80, "rate='-20%'")]
    [InlineData(200, "rate='+100%'")]
    [InlineData(500, "rate='+100%'")]
    public void BuildSsml_AppliesSpeedAndClamps(int speed, string rate) =>
        Assert.Contains(rate, SpeechSynthesisService.BuildSsml("тест", SpeechTone.Normal, speed));

    [Fact]
    public void Speak_UsesSelectedVoiceAndTone()
    {
        string? spoken = null;
        SpeechTone tone = SpeechTone.Normal;
        string? voice = null;
        var service = new SpeechSynthesisService(
            (text, speechTone, voiceId, _) =>
            {
                spoken = text;
                tone = speechTone;
                voice = voiceId;
                return Task.CompletedTask;
            },
            () => Voices)
        {
            SelectedVoiceId = "zira"
        };

        service.Speak("Привет", SpeechTone.Angry);

        Assert.Equal("Привет", spoken);
        Assert.Equal(SpeechTone.Angry, tone);
        Assert.Equal("zira", voice);
    }

    [Fact]
    public void Speak_WhenDisabled_DoesNotCallBackend()
    {
        int calls = 0;
        var service = new SpeechSynthesisService(
            (_, _, _, _) => { calls++; return Task.CompletedTask; },
            () => Voices)
        {
            IsEnabled = false
        };

        service.Speak("Привет");

        Assert.Equal(0, calls);
    }

    [Fact]
    public void Cancel_CancelsActiveSpeech()
    {
        CancellationToken token = default;
        var service = new SpeechSynthesisService(
            (_, _, _, ct) => { token = ct; return Task.CompletedTask; },
            () => Voices);

        service.Speak("Привет");
        Assert.False(token.IsCancellationRequested);
        service.Cancel();

        Assert.True(token.IsCancellationRequested);
    }
}
