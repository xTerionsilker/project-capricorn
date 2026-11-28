using System.Windows;
using System.Windows.Threading;
using ProjectCapricorn.Views;

namespace ProjectCapricorn.Services;

public class SpeechBubbleService
{
    private SpeechBubbleWindow? _window;
    private readonly SoundService? _sound;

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
            if (Application.Current?.MainWindow != null)
            {
                _window.Owner = Application.Current.MainWindow;
            }
        }
    }

    private static Dispatcher? ActiveDispatcher =>
        Application.Current?.Dispatcher is { HasShutdownStarted: false, HasShutdownFinished: false } d ? d : null;

    public void Show(string message, string? header = null, string? status = null, int displaySeconds = 4)
    {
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
        ActiveDispatcher?.Invoke(() =>
        {
            _window?.Close();
            _window = null;
        });
    }
}
