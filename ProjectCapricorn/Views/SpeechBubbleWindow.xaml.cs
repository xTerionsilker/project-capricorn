using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace ProjectCapricorn.Views;

public partial class SpeechBubbleWindow : Window
{
    private readonly DispatcherTimer _autoHideTimer;

    public SpeechBubbleWindow()
    {
        InitializeComponent();
        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            Hide();
        };
    }

    public void ShowText(string message, string? header = null, string? status = null, int displaySeconds = 4)
    {
        MessageText.Text = message;
        if (!string.IsNullOrEmpty(header)) HeaderTag.Text = header;
        if (!string.IsNullOrEmpty(status)) StatusTag.Text = status;

        _autoHideTimer.Stop();
        _autoHideTimer.Interval = TimeSpan.FromSeconds(Math.Max(2, displaySeconds));
        _autoHideTimer.Start();

        if (!IsVisible)
        {
            Show();
        }
    }

    public void UpdatePosition(double petLeft, double petTop, double petWidth, double petHeight)
    {
        UpdateLayout();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bubbleWidth = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
        double bubbleHeight = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

        double targetLeft = petLeft + (petWidth / 2.0) - (bubbleWidth / 2.0);
        double targetTop = petTop - bubbleHeight + 8;

        var workArea = SystemParameters.WorkArea;
        if (targetTop < workArea.Top)
        {
            targetTop = petTop + petHeight - 8;
        }

        targetLeft = Math.Clamp(targetLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - bubbleWidth));
        targetTop = Math.Clamp(targetTop, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - bubbleHeight));

        Left = targetLeft;
        Top = targetTop;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _autoHideTimer.Stop();
        Hide();
    }
}
