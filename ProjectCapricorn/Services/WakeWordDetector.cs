using System.Text.RegularExpressions;

namespace ProjectCapricorn.Services;

public partial class WakeWordDetector
{
    [GeneratedRegex(@"[^\w\s]")]
    private static partial Regex NonWordOrWhitespaceRegex();

    private static readonly string[] WakeWords = ["капри", "каприкорн", "capri", "capricorn"];
    private static readonly string[] IgnoredPrefixes = ["эй", "привет", "слушай", "ну", "ок", "hey", "hello", "hi"];
    private readonly TimeSpan _activeDuration = TimeSpan.FromSeconds(5);
    private DateTime _activeUntil = DateTime.MinValue;

    public bool IsInActiveWindow => DateTime.UtcNow <= _activeUntil;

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

        if (wakeIndex >= 0)
        {
            _activeUntil = DateTime.UtcNow + _activeDuration;

            if (wakeIndex + 1 < tokens.Length)
            {
                commandText = string.Join(" ", tokens.Skip(wakeIndex + 1));
                isWakeTriggered = false;
            }
            else
            {
                isWakeTriggered = true;
            }
            return true;
        }

        if (IsInActiveWindow)
        {
            commandText = string.Join(" ", tokens);
            _activeUntil = DateTime.MinValue;
            return true;
        }

        return false;
    }

    public void Reset()
    {
        _activeUntil = DateTime.MinValue;
    }
}
