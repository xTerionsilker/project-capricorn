using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт локального озвучивания реплик Капри.
/// </summary>
public interface ISpeechOutput : IDisposable
{
    /// <summary>Включено ли озвучивание.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Выбранный голос (<c>null</c> — авто: лучший женский).</summary>
    string? SelectedVoiceId { get; set; }

    /// <summary>Скорость речи в процентах (80–200).</summary>
    int SpeedPercent { get; set; }

    /// <summary>Доступные локальные голоса.</summary>
    IReadOnlyList<SpeechVoiceInfo> GetVoices();

    /// <summary>Озвучивает реплику, прерывая предыдущую.</summary>
    /// <param name="text">Текст реплики.</param>
    /// <param name="tone">Окраска голоса.</param>
    void Speak(string text, SpeechTone tone = SpeechTone.Normal);

    /// <summary>Останавливает текущее озвучивание.</summary>
    void Cancel();
}
