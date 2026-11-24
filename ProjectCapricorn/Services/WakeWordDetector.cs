namespace ProjectCapricorn.Services;

public class WakeWordDetector
{
    private static readonly string[] WakeWords = ["капри", "каприкорн", "capri", "capricorn"];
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

        string normalized = rawText.Trim().ToLowerInvariant();

        foreach (var wake in WakeWords)
        {
            if (normalized == wake)
            {
                _activeUntil = DateTime.UtcNow + _activeDuration;
                isWakeTriggered = true;
                return true;
            }

            if (normalized.StartsWith(wake + " ", StringComparison.Ordinal))
            {
                commandText = normalized[(wake.Length + 1)..].Trim();
                _activeUntil = DateTime.UtcNow + _activeDuration;
                return true;
            }
        }

        if (IsInActiveWindow)
        {
            commandText = normalized;
            _activeUntil = DateTime.MinValue; // Command received, reset window
            return true;
        }

        return false;
    }

    public void Reset()
    {
        _activeUntil = DateTime.MinValue;
    }
}
