using System.Collections.Frozen;

namespace ProjectCapricorn.Services;

public partial class WakeWordDetector
{
    private static readonly FrozenSet<string> WakeWords =
        new[] { "капри", "каприкорн", "capri", "capricorn", "любимая", "милая" }.ToFrozenSet(StringComparer.Ordinal);

    // Длинные формы раньше коротких — для склеенных токенов вида «каприкорнпауза».
    private static readonly string[] WakeWordsLongestFirst =
        ["каприкорн", "capricorn", "капри", "capri", "любимая", "милая"];

    private static readonly FrozenSet<string> IgnoredPrefixes =
        new[] { "эй", "привет", "слушай", "ну", "ок", "hey", "hello", "hi" }.ToFrozenSet(StringComparer.Ordinal);

    private readonly TimeSpan _activeDuration = TimeSpan.FromSeconds(5);
    private readonly Lock _syncLock = new();
    private DateTime _activeUntil = DateTime.MinValue;

    public bool FuzzyEnabled { get; set; } = true;

    public bool IsInActiveWindow
    {
        get
        {
            lock (_syncLock)
            {
                return DateTime.UtcNow <= _activeUntil;
            }
        }
    }

    public bool ProcessInput(string rawText, out string? commandText, out bool isWakeTriggered)
    {
        commandText = null;
        isWakeTriggered = false;

        if (string.IsNullOrWhiteSpace(rawText))
        {
            return false;
        }

        string[] tokens = VoiceTextNormalizer.Tokenize(rawText);
        if (tokens.Length == 0) return false;

        if (TryFindWakeToken(tokens, out int commandStartIndex, out string? gluedRemainder))
        {
            string[] commandTokens = commandStartIndex < tokens.Length
                ? tokens[commandStartIndex..]
                : [];

            lock (_syncLock)
            {
                if (gluedRemainder != null)
                {
                    commandTokens = [gluedRemainder, .. commandTokens];
                }

                if (commandTokens.Length > 0)
                {
                    _activeUntil = DateTime.MinValue;
                    commandText = string.Join(" ", commandTokens);
                    isWakeTriggered = false;
                }
                else
                {
                    _activeUntil = DateTime.UtcNow + _activeDuration;
                    isWakeTriggered = true;
                }
            }
            return true;
        }

        lock (_syncLock)
        {
            if (DateTime.UtcNow <= _activeUntil)
            {
                commandText = string.Join(" ", tokens);
                _activeUntil = DateTime.MinValue;
                return true;
            }
        }

        return false;
    }

    private bool TryFindWakeToken(string[] tokens, out int commandStartIndex, out string? gluedRemainder)
    {
        commandStartIndex = -1;
        gluedRemainder = null;

        for (int i = 0; i < tokens.Length; i++)
        {
            if (!HasValidPrefix(tokens, i)) continue;

            string token = tokens[i];

            if (WakeWords.Contains(token))
            {
                commandStartIndex = i + 1;
                return true;
            }

            if (!FuzzyEnabled) continue;

            // Склеенная форма: STT слил обращение с командой («каприпауза»).
            foreach (string wakeWord in WakeWordsLongestFirst)
            {
                if (token.Length > wakeWord.Length + 1
                    && token.StartsWith(wakeWord, StringComparison.Ordinal)
                    && token[wakeWord.Length..].Length >= 2)
                {
                    gluedRemainder = token[wakeWord.Length..];
                    commandStartIndex = i + 1;
                    return true;
                }
            }

            // Разорванная форма: STT разрезал обращение («кап ри пауза»).
            if (i + 1 < tokens.Length
                && tokens[i].Length >= 2
                && tokens[i + 1].Length >= 2
                && IsWakeLike(tokens[i] + tokens[i + 1]))
            {
                commandStartIndex = i + 2;
                return true;
            }

            if (IsWakeLike(token))
            {
                commandStartIndex = i + 1;
                return true;
            }
        }

        return false;
    }

    private bool HasValidPrefix(string[] tokens, int wakeIndex)
    {
        for (int p = 0; p < wakeIndex; p++)
        {
            if (IgnoredPrefixes.Contains(tokens[p])) continue;
            if (FuzzyEnabled && IsIgnoredPrefixFuzzy(tokens[p])) continue;
            return false;
        }

        return true;
    }

    private static bool IsIgnoredPrefixFuzzy(string token)
    {
        string skeleton = VoiceTextNormalizer.PhoneticSkeleton(token);
        if (skeleton.Length == 0) return false;

        foreach (string prefix in IgnoredPrefixes)
        {
            if (skeleton == VoiceTextNormalizer.PhoneticSkeleton(prefix)) return true;
        }

        return false;
    }

    private static bool IsWakeLike(string token)
    {
        foreach (string wakeWord in WakeWords)
        {
            if (VoiceTextNormalizer.PhoneticSkeleton(token) == VoiceTextNormalizer.PhoneticSkeleton(wakeWord))
            {
                return true;
            }

            int maxLength = Math.Max(token.Length, wakeWord.Length);
            int allowed = VoiceTextNormalizer.AllowedDistance(maxLength);
            if (allowed >= 1 && VoiceTextNormalizer.DamerauLevenshtein(token, wakeWord, allowed) <= allowed)
            {
                return true;
            }
        }

        return false;
    }

    public void Reset()
    {
        lock (_syncLock)
        {
            _activeUntil = DateTime.MinValue;
        }
    }
}
