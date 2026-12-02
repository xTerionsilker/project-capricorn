using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class SpeechTranscriptWindow : Window
{
    private const double ChamferSize = 10.0;
    private const string IdlePlaceholder = "Слушаю команду...";
    private static readonly Brush IdleBrush = new SolidColorBrush(Color.FromRgb(0x8c, 0x98, 0xb3));
    private static readonly Brush ActiveBrush = new SolidColorBrush(Color.FromRgb(0xf0, 0xf1, 0xf5));

    private bool _isHiding;

    static SpeechTranscriptWindow()
    {
        IdleBrush.Freeze();
        ActiveBrush.Freeze();
    }

    public SpeechTranscriptWindow()
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, TranscriptContentClip, maxShiftX: 2.0);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
        WindowClickThroughHelper.EnableClickThrough(this);
    }

    public void SetActive(bool active, string? engineLabel = null)
    {
        if (!string.IsNullOrWhiteSpace(engineLabel))
        {
            EngineTag.Text = engineLabel;
        }

        if (active)
        {
            if (!IsVisible || _isHiding)
            {
                _isHiding = false;
                if (!IsVisible) Show();
                WindowAnimationHelper.PlayGlitchOpen(this, WindowTranslate, WindowScale, sound: null);
            }
            return;
        }

        if (!IsVisible || _isHiding) return;

        _isHiding = true;
        WindowAnimationHelper.PlayGlitchClose(this, WindowTranslate, WindowScale, sound: null, () =>
        {
            if (_isHiding)
            {
                _isHiding = false;
                Hide();
                ResetToIdle();
            }
        });
    }

    public void SetTranscript(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        TranscriptText.Text = text.Trim();
        TranscriptText.Foreground = ActiveBrush;
    }

    public void UpdatePosition(double petLeft, double petTop, double petWidth, double petHeight)
    {
        UpdateLayout();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
        double height = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

        double targetLeft = petLeft + (petWidth / 2.0) - (width / 2.0);
        double targetTop = petTop + petHeight - 6;

        var workArea = SystemParameters.WorkArea;
        if (targetTop + height > workArea.Bottom)
        {
            targetTop = petTop - height + 6;
        }

        targetLeft = Math.Clamp(targetLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
        targetTop = Math.Clamp(targetTop, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));

        Left = targetLeft;
        Top = targetTop;
    }

    private void ResetToIdle()
    {
        TranscriptText.Text = IdlePlaceholder;
        TranscriptText.Foreground = IdleBrush;
    }

    private void TranscriptContainer_SizeChanged(object sender, SizeChangedEventArgs e)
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

        TranscriptFrame.Data = geometry;
        TranscriptContentClip.Clip = geometry;
    }
}