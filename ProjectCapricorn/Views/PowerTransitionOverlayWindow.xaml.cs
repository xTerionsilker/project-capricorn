using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class PowerTransitionOverlayWindow : Window
{
    private const double ProgressBarInnerWidth = 430.0;
    private readonly SystemPowerAction _action;
    private readonly ISoundPlayer? _sound;
    private readonly Action _onAnimationCompleted;
    private bool _completed;

    public PowerTransitionOverlayWindow(
        Rect boundsDip,
        SystemPowerAction action,
        ISoundPlayer? sound,
        Action onAnimationCompleted)
    {
        InitializeComponent();
        _action = action;
        _sound = sound;
        _onAnimationCompleted = onAnimationCompleted;

        Left = boundsDip.Left;
        Top = boundsDip.Top;
        Width = boundsDip.Width;
        Height = boundsDip.Height;

        ApplyActionTheme();
        SourceInitialized += (_, _) => WindowClickThroughHelper.HideFromTaskSwitcher(this);
        Loaded += (_, _) => _ = RunTransitionSequenceAsync();
    }

    private void ApplyActionTheme()
    {
        (string tag, string code, string title, string subStatus, string hexColor) = _action switch
        {
            SystemPowerAction.Shutdown => (
                "[SYS::POWER_DOWN]",
                "0xDEAD0001",
                "INITIATING SYSTEM SHUTDOWN...",
                "FLUSHING BUFFERS // CUTTING POWER RAIL",
                "#fe092b"),
            SystemPowerAction.Restart => (
                "[SYS::REBOOT_SEQ]",
                "0xC0000409",
                "INITIATING SYSTEM REBOOT...",
                "CYCLING KERNEL // PREPARING WARM RESET",
                "#4280f1"),
            _ => (
                "[SYS::SESSION_LOCK]",
                "0x00000501",
                "SEALING WORKSTATION SESSION...",
                "ENCRYPTING CONSOLE // LOCKING INPUT",
                "#0fff55")
        };

        var accent = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
        accent.Freeze();

        HeaderTagText.Text = tag;
        HeaderTagText.Foreground = accent;
        TelemetryCodeText.Text = code;
        TitleText.Text = title;
        SubStatusText.Text = subStatus;
        HudPanel.BorderBrush = accent;
        ProgressFill.Fill = accent;
    }

    private async Task RunTransitionSequenceAsync()
    {
        try
        {
            _sound?.Play(SoundEffect.GlitchBurst);
            BackdropRect.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 0.94, TimeSpan.FromMilliseconds(240)));
            HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(180)));
            PlayGlitchJitter();

            await Task.Delay(240);

            var progressAnim = new DoubleAnimation(0.0, ProgressBarInnerWidth, TimeSpan.FromMilliseconds(620))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            ProgressFill.BeginAnimation(WidthProperty, progressAnim);

            await Task.Delay(660);

            await PlayCollapsePhaseAsync();
        }
        finally
        {
            await CompleteAndInvokePowerActionAsync();
        }
    }

    private void PlayGlitchJitter()
    {
        var shift = new DoubleAnimationUsingKeyFrames();
        shift.KeyFrames.Add(new DiscreteDoubleKeyFrame(-14, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        shift.KeyFrames.Add(new DiscreteDoubleKeyFrame(10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(75))));
        shift.KeyFrames.Add(new DiscreteDoubleKeyFrame(-6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(115))));
        shift.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(155))));
        StageTranslate.BeginAnimation(TranslateTransform.XProperty, shift);
    }

    private async Task PlayCollapsePhaseAsync()
    {
        if (_action == SystemPowerAction.Lock)
        {
            _sound?.Play(SoundEffect.UiClose);
            SubStatusText.Text = "SESSION SEALED // EXECUTING LOCK";
            StageScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, 0.04, TimeSpan.FromMilliseconds(220)));
            HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(220)));
            await Task.Delay(240);
            return;
        }

        _sound?.Play(SoundEffect.ShutdownPowerOff);
        StageScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, 0.02, TimeSpan.FromMilliseconds(130)));
        StageScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, 1.25, TimeSpan.FromMilliseconds(130)));
        HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(130)));
        await Task.Delay(130);

        CrtBeamLine.Opacity = 1.0;
        BeamScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(220)));
        CrtBeamLine.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(240)));
        await Task.Delay(250);
    }

    private async Task CompleteAndInvokePowerActionAsync()
    {
        if (_completed) return;
        _completed = true;

        try
        {
            _onAnimationCompleted();
        }
        finally
        {
            if (_action != SystemPowerAction.Lock)
            {
                await Task.Delay(3000);
            }
            Close();
        }
    }
}
