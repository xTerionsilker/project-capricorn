namespace ProjectCapricorn.Models;

/// <summary>Эмоциональная окраска озвучиваемой реплики Капри.</summary>
public enum SpeechTone
{
    Normal = 0,
    Whisper = 1,
    Angry = 2
}

/// <summary>
/// Описание голоса, доступного для озвучивания реплик.
/// </summary>
/// <param name="Id">Идентификатор голоса для сохранения в настройках.</param>
/// <param name="Name">Отображаемое имя голоса.</param>
/// <param name="Language">Язык голоса (например, ru-RU).</param>
/// <param name="IsFemale">Женский ли это голос.</param>
/// <param name="IsNatural">Natural-голос Windows (в отличие от классического SAPI).</param>
public readonly record struct SpeechVoiceInfo(
    string Id,
    string Name,
    string Language,
    bool IsFemale,
    bool IsNatural)
{
    /// <summary>Подходит ли голос для роли Капри (женский, приоритет русского).</summary>
    public int PreferenceScore =>
        (IsFemale ? 8 : 0) +
        (Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? 4 : 0) +
        (IsNatural ? 2 : 0);
}

/// <summary>Выбор лучшего голоса для роли Капри.</summary>
public static class SpeechVoiceSelection
{
    /// <summary>Возвращает идентификатор лучшего голоса (женского, предпочтительно русского).</summary>
    /// <param name="voices">Доступные голоса.</param>
    public static string? PreferredVoiceId(this IReadOnlyList<SpeechVoiceInfo> voices) =>
        voices.Count == 0
            ? null
            : voices
                .OrderByDescending(voice => voice.PreferenceScore)
                .ThenBy(voice => voice.Name, StringComparer.Ordinal)
                .First().Id;
}
