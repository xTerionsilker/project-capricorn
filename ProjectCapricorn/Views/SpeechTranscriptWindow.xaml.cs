using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class SpeechTranscriptWindow : Window
{
    private const double ChamferSize = 10.0;
    private const string IdlePlaceholder = "Слушаю команду…";

    private bool _isHiding;
    private string _lastTranscript = string.Empty;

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

        string trimmed = text.Trim();
        if (string.Equals(trimmed, _lastTranscript, StringComparison.Ordinal)) return;

        // Стабильный префикс (до последнего пробела перед расхождением) остаётся белым,
        // а хвост — новые/исправленные STT слова — вспыхивает зелёным и затухает:
        // partial-ы больше не «мигают» всей строкой.
        int boundary = FindStableBoundary(_lastTranscript, trimmed);
        _lastTranscript = trimmed;

        TranscriptText.Foreground = CapriPalette.GhostWhite;
        TranscriptText.Inlines.Clear();
        if (boundary > 0)
        {
            TranscriptText.Inlines.Add(new Run(trimmed[..boundary]));
        }

        string tail = trimmed[boundary..];
        if (tail.Length == 0) return;

        var tailRun = new Run(tail);
        if (!WindowAnimationHelper.AreEffectsSuppressed)
        {
            var brush = new SolidColorBrush(Color.FromRgb(0x75, 0xfc, 0x7c));
            tailRun.Foreground = brush;
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(CapriPalette.GhostWhite.Color, TimeSpan.FromMilliseconds(450)));
        }
        TranscriptText.Inlines.Add(tailRun);
    }

    private static int FindStableBoundary(string previous, string next)
    {
        if (previous.Length == 0) return 0;

        int limit = Math.Min(previous.Length, next.Length);
        int i = 0;
        while (i < limit && previous[i] == next[i]) i++;
        if (i == 0) return 0;

        return next.LastIndexOf(' ', i - 1) + 1;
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
        _lastTranscript = string.Empty;
        TranscriptText.Text = IdlePlaceholder;
        TranscriptText.Foreground = CapriPalette.IdleText;
    }

    private void TranscriptContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        HudGeometryHelper.ApplyChamfer(TranscriptFrame, TranscriptContentClip, e.NewSize.Width, e.NewSize.Height, ChamferSize);
    }
}