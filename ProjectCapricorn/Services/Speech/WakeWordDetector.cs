using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace ProjectCapricorn.Services;

public partial class WakeWordDetector
{
    [GeneratedRegex(@"[^\w\s]")]
    private static partial Regex NonWordOrWhitespaceRegex();

    private static readonly FrozenSet<string> WakeWords =
        new[] { "капри", "каприкорн", "capri", "capricorn", "любимая", "милая" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> IgnoredPrefixes =
        new[] { "эй", "привет", "слушай", "ну", "ок", "hey", "hello", "hi" }.ToFrozenSet(StringComparer.Ordinal);
    private readonly TimeSpan _activeDuration = TimeSpan.FromSeconds(5);
    private readonly Lock _syncLock = new();
    private DateTime _activeUntil = DateTime.MinValue;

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

        string clean = NonWordOrWhitespaceRegex().Replace(rawText.ToLowerInvariant(), " ");
        string[] tokens = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return false;

        int wakeIndex = -1;
        for (int i = 0; i < tokens.Length; i++)
        {
            if (WakeWords.Contains(tokens[i]))
            {
                bool validPrefix = true;
                for (int p = 0; p < i; p++)
                {
                    if (!IgnoredPrefixes.Contains(tokens[p]))
                    {
                        validPrefix = false;
                        break;
                    }
                }

                if (validPrefix)
                {
                    wakeIndex = i;
                    break;
                }
            }
        }

        lock (_syncLock)
        {
            if (wakeIndex >= 0)
            {
                if (wakeIndex + 1 < tokens.Length)
                {
                    _activeUntil = DateTime.MinValue;
                    commandText = string.Join(" ", tokens.Skip(wakeIndex + 1));
                    isWakeTriggered = false;
                }
                else
                {
                    _activeUntil = DateTime.UtcNow + _activeDuration;
                    isWakeTriggered = true;
                }
                return true;
            }

            if (DateTime.UtcNow <= _activeUntil)
            {
                commandText = string.Join(" ", tokens);
                _activeUntil = DateTime.MinValue;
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
