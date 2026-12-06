using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public enum SpeechBubblePriority
{
    Ambient = 0,
    Normal = 1,
    Command = 2
}

public interface ISpeechBubbleView
{
    event Action? Hidden;
    void ShowText(string message, string? header = null, string? status = null, int displaySeconds = 4);
    void UpdatePosition(double left, double top, double width, double height);
    void Close();
}

public interface ISpeechBubblePresenter
{
    Func<(double Left, double Top, double Width, double Height)>? PositionProvider { get; set; }
    bool HasActivePriorityMessage(DateTimeOffset? nowUtc = null);
    void Show(
        string message,
        string? header = null,
        string? status = null,
        int displaySeconds = 4,
        SpeechBubblePriority priority = SpeechBubblePriority.Command);
    void UpdatePosition(double left, double top, double width, double height);
    void Close();
}

public class SpeechBubbleService : ISpeechBubblePresenter
{
    private ISpeechBubbleView? _window;
    private readonly ISoundPlayer? _sound;
    private readonly IUiDispatcher? _dispatcher;
    private readonly Func<ISpeechBubbleView>? _viewFactory;
    private readonly ISpeechOutput? _speech;
    private readonly object _stateLock = new();
    private SpeechBubblePriority _activePriority = SpeechBubblePriority.Ambient;
    private DateTimeOffset _activeUntilUtc = DateTimeOffset.MinValue;

    public SpeechBubbleService(
        ISoundPlayer? sound = null,
        IUiDispatcher? dispatcher = null,
        Func<ISpeechBubbleView>? viewFactory = null,
        ISpeechOutput? speech = null)
    {
        _sound = sound;
        _dispatcher = dispatcher;
        _viewFactory = viewFactory;
        _speech = speech;
    }

    public Func<(double Left, double Top, double Width, double Height)>? PositionProvider { get; set; }

    public void EnsureWindowCreated()
    {
        if (_window == null && _viewFactory != null)
        {
            _window = _viewFactory();
            _window.Hidden += ClearActiveDisplayState;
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

    private IUiDispatcher? ActiveDispatcher =>
        _dispatcher is { IsAvailable: true } d ? d : null;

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

        _speech?.Speak(message, ResolveTone(status));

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

    private static SpeechTone ResolveTone(string? status) => status switch
    {
        "TRICK" => SpeechTone.Angry,
        "WHISPER" => SpeechTone.Whisper,
        _ => SpeechTone.Normal
    };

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
