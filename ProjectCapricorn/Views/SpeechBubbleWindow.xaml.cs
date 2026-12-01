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
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, BubbleContentClip, maxShiftX: 2.0);
        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            _isHiding = true;
            WindowAnimationHelper.PlayGlitchClose(this, WindowTranslate, WindowScale, sound: null, () =>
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
            WindowAnimationHelper.PlayGlitchOpen(this, WindowTranslate, WindowScale, sound: null);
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
        double w = e.NewSize.Width;
        double h = e.NewSize.Height;
        if (w <= 0 || h <= 0) return;

        double c = Math.Min(ChamferSize, Math.Min(w, h) / 2.0);
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(c, 0), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(w, 0), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w, h - c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w - c, h), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, h), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, c), isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();

        BubbleFrame.Data = geometry;
        BubbleContentClip.Clip = geometry;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _autoHideTimer.Stop();
        _isHiding = false;
        Hide();
        Hidden?.Invoke();
    }
}
