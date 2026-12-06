namespace ProjectCapricorn.Models;

public enum SpeechTone
{
    Normal = 0,
    Whisper = 1,
    Angry = 2
}

public readonly record struct SpeechVoiceInfo(
    string Id,
    string Name,
    string Language,
    bool IsFemale,
    bool IsNatural)
{
    public int PreferenceScore =>
        (IsFemale ? 8 : 0) +
        (Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase) ? 4 : 0) +
        (IsNatural ? 2 : 0);
}

public static class SpeechVoiceSelection
{
    public static string? PreferredVoiceId(this IReadOnlyList<SpeechVoiceInfo> voices) =>
        voices.Count == 0
            ? null
            : voices
                .OrderByDescending(voice => voice.PreferenceScore)
                .ThenBy(voice => voice.Name, StringComparer.Ordinal)
                .First().Id;
}
