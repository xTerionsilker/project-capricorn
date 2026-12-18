using System.Windows;
using System.Windows.Media;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class SpeechTranscriptWindow : Window
{
    private const double ChamferSize = 10.0;
    private const string IdlePlaceholder = "Слушаю команду…";

    private bool _isHiding;

    public SpeechTranscriptWindow()
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, TranscriptContentClip, maxShiftX: 2.0);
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
                WindowAnimationHelper.PlaySeamOpen(this, WindowTranslate, WindowScale, sound: null, compact: true);
            }
            return;
        }

        if (!IsVisible || _isHiding) return;

        _isHiding = true;
        WindowAnimationHelper.PlaySeamClose(this, WindowTranslate, WindowScale, sound: null, compact: true, onComplete: () =>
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
        TranscriptText.Foreground = CapriPalette.GhostWhite;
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
        TranscriptText.Foreground = CapriPalette.IdleText;
    }

    private void TranscriptContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        HudGeometryHelper.ApplyChamfer(TranscriptFrame, TranscriptContentClip, e.NewSize.Width, e.NewSize.Height, ChamferSize);
    }
}