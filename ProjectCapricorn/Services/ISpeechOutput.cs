using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface ISpeechOutput : IDisposable
{
    bool IsEnabled { get; set; }

    string? SelectedVoiceId { get; set; }

    int SpeedPercent { get; set; }

    IReadOnlyList<SpeechVoiceInfo> GetVoices();

    void Speak(string text, SpeechTone tone = SpeechTone.Normal);

    void Cancel();
}
