using System.Windows;
using System.Windows.Threading;
using ProjectCapricorn.Views;

namespace ProjectCapricorn.Services;

public enum SpeechBubblePriority
{
    Ambient = 0,
    Normal = 1,
    Command = 2
}

public class SpeechBubbleService
{
    private SpeechBubbleWindow? _window;
    private readonly SoundService? _sound;
    private readonly object _stateLock = new();
    private SpeechBubblePriority _activePriority = SpeechBubblePriority.Ambient;
    private DateTimeOffset _activeUntilUtc = DateTimeOffset.MinValue;

    public SpeechBubbleService(SoundService? sound = null)
    {
        _sound = sound;
    }

    public Func<(double Left, double Top, double Width, double Height)>? PositionProvider { get; set; }

    public void EnsureWindowCreated()
    {
        if (_window == null)
        {
            _window = new SpeechBubbleWindow();
            _window.Hidden += ClearActiveDisplayState;
            if (Application.Current?.MainWindow != null)
            {
                _window.Owner = Application.Current.MainWindow;
            }
        }
    }

    public bool HasActivePriorityMessage(DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
        lock (_stateLock)
        {
            return now < _activeUntilUtc && _activePriority > SpeechBubblePriority.Ambient;
        }
    }

    public bool TryReserveDisplay(SpeechBubblePriority priority, int displaySeconds, DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
        int clampedSeconds = Math.Max(2, displaySeconds);
        lock (_stateLock)
        {
            if (now < _activeUntilUtc && priority < _activePriority)
            {
                return false;
            }

            _activePriority = priority;
            _activeUntilUtc = now.AddSeconds(clampedSeconds);
            return true;
        }
    }

    public void ClearActiveDisplayState()
    {
        lock (_stateLock)
        {
            _activePriority = SpeechBubblePriority.Ambient;
            _activeUntilUtc = DateTimeOffset.MinValue;
        }
    }

    private static Dispatcher? ActiveDispatcher =>
        Application.Current?.Dispatcher is { HasShutdownStarted: false, HasShutdownFinished: false } d ? d : null;

    public void Show(
        string message,
        string? header = null,
        string? status = null,
        int displaySeconds = 4,
        SpeechBubblePriority priority = SpeechBubblePriority.Command)
    {
        if (!TryReserveDisplay(priority, displaySeconds))
        {
            return;
        }

        ActiveDispatcher?.BeginInvoke(() =>
        {
            EnsureWindowCreated();
            _window?.ShowText(message, header, status, displaySeconds);
            _sound?.Play(SoundEffect.BubbleBlip);
            if (PositionProvider != null)
            {
                var (left, top, width, height) = PositionProvider();
                _window?.UpdatePosition(left, top, width, height);
            }
        });
    }

    public void UpdatePosition(double left, double top, double width, double height)
    {
        ActiveDispatcher?.BeginInvoke(() =>
        {
            _window?.UpdatePosition(left, top, width, height);
        });
    }

    public void Close()
    {
        ClearActiveDisplayState();
        ActiveDispatcher?.Invoke(() =>
        {
            if (_window != null)
            {
                _window.Hidden -= ClearActiveDisplayState;
                _window.Close();
                _window = null;
            }
        });
    }
}
