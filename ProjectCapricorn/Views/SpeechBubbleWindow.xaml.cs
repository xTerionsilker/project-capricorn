using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class SpeechBubbleWindow : Window, ISpeechBubbleView
{
    private const double ChamferSize = 10.0;
    private readonly DispatcherTimer _autoHideTimer;
    private bool _isHiding;

    public event Action? Hidden;

    public SpeechBubbleWindow()
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, BubbleContentClip, maxShiftX: 2.0);
        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            _isHiding = true;
            WindowAnimationHelper.PlaySeamClose(this, WindowTranslate, WindowScale, sound: null, compact: true, onComplete: () =>
            {
                if (_isHiding)
                {
                    _isHiding = false;
                    Hide();
                    Hidden?.Invoke();
                }
            });
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
    }

    public void ShowText(string message, string? header = null, string? status = null, int displaySeconds = 4)
    {
        MessageText.Text = message;
        if (!string.IsNullOrEmpty(header)) HeaderTag.Text = header;
        if (!string.IsNullOrEmpty(status)) StatusTag.Text = status;

        _autoHideTimer.Stop();
        _autoHideTimer.Interval = TimeSpan.FromSeconds(Math.Max(2, displaySeconds));
        _autoHideTimer.Start();

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            WindowAnimationHelper.PlaySeamOpen(this, WindowTranslate, WindowScale, sound: null, compact: true);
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

    private void BubbleContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        HudGeometryHelper.ApplyChamfer(BubbleFrame, BubbleContentClip, e.NewSize.Width, e.NewSize.Height, ChamferSize);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _autoHideTimer.Stop();
        _isHiding = false;
        Hide();
        Hidden?.Invoke();
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _autoHideTimer.Stop();
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (IsVisible && !_isHiding) _autoHideTimer.Start();
    }
}
