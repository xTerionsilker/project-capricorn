using System.Windows;
using ProjectCapricorn.Views;

namespace ProjectCapricorn.Services;

public class SpeechBubbleService
{
    private SpeechBubbleWindow? _window;

    public void EnsureWindowCreated()
    {
        if (_window == null)
        {
            _window = new SpeechBubbleWindow();
        }
    }

    public void Show(string message, string? header = null, string? status = null, int displaySeconds = 4)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            EnsureWindowCreated();
            _window?.ShowText(message, header, status, displaySeconds);
        });
    }

    public void UpdatePosition(double left, double top, double width, double height)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _window?.UpdatePosition(left, top, width, height);
        });
    }

    public void Close()
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            _window?.Close();
            _window = null;
        });
    }
}
