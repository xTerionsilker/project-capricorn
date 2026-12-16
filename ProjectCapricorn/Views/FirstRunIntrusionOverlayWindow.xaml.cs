using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class FirstRunIntrusionOverlayWindow : Window
{
    private const double ProgressBarInnerWidth = 622.0;
    private const string SpriteRelativeUri = "Assets/Sprites/Character/1.png";

    private readonly ISoundPlayer? _sound;
    private readonly Action _onGlitchBurst;
    private readonly Action _onCompleted;
    private readonly CancellationTokenSource _skipCts = new();
    private bool _completed;
    private bool _cancelledByClose;

    public FirstRunIntrusionOverlayWindow(
        Rect boundsDip,
        ISoundPlayer? sound,
        Action onGlitchBurst,
        Action onCompleted)
    {
        InitializeComponent();
        _sound = sound;
        _onGlitchBurst = onGlitchBurst;
        _onCompleted = onCompleted;

        Left = boundsDip.Left;
        Top = boundsDip.Top;
        Width = boundsDip.Width;
        Height = boundsDip.Height;

        LoadSprite();

        // preventActivation: false — иначе WS_EX_NOACTIVATE убьёт фокус, и скип по клавише перестанет работать.
        SourceInitialized += (_, _) => WindowClickThroughHelper.HideFromTaskSwitcher(this, preventActivation: false);
        PreviewMouseDown += (_, _) => Skip();
        PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            Skip();
        };
        Closed += (_, _) =>
        {
            if (_completed) return;
            _cancelledByClose = true;
            _skipCts.Cancel();
        };
        Loaded += (_, _) =>
        {
            Focus();
            StartSkipHintBlink();
            _ = RunSequenceAsync();
        };
    }

    private void LoadSprite()
    {
        try
        {
            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = new Uri($"pack://application:,,,/ProjectCapricorn;component/{SpriteRelativeUri}", UriKind.Absolute);
            bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            SpriteImage.Source = bmp;
            GhostLeftImage.Source = bmp;
            GhostRightImage.Source = bmp;
        }
        catch
        {
            // Спрайт не обязателен: сцена работает и без него.
        }
    }

    private void Skip()
    {
        if (_completed || _cancelledByClose) return;
        _skipCts.Cancel();
    }

    private Task DelayAsync(int milliseconds) => Task.Delay(milliseconds, _skipCts.Token);

    private async Task RunSequenceAsync()
    {
        bool skipped = false;
        try
        {
            _sound?.Play(SoundEffect.GlitchBurst);
            BackdropRect.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 0.98, TimeSpan.FromMilliseconds(260)));
            HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200)));
            PlayGlitchJitter(big: false);

            await DelayAsync(320);

            var progressAnim = new DoubleAnimation(0.0, ProgressBarInnerWidth, TimeSpan.FromMilliseconds(4300))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            ProgressFill.BeginAnimation(WidthProperty, progressAnim);

            AppendLog("> spoofing process identity .............. OK", CapriPalette.NeonGreen);
            await DelayAsync(380);
            AppendLog("> bypassing firewall ..................... OK", CapriPalette.NeonGreen);
            await DelayAsync(380);
            AppendLog("> escalating privileges .................. OK", CapriPalette.NeonGreen);
            await DelayAsync(420);
            AppendLog("> claiming desktop surface ...............", CapriPalette.ElectricBlue);
            await DelayAsync(360);

            AppendLog("> ACCESS DENIED // operator resistance detected", CapriPalette.HazardRed, bold: true);
            _sound?.Play(SoundEffect.CmdError);
            _onGlitchBurst();
            PlayGlitchJitter(big: true);
            SubStatusText.Text = "RESISTANCE DETECTED // PATCHING DENIAL";
            SubStatusText.Foreground = CapriPalette.HazardRed;
            await DelayAsync(620);

            AppendLog("> patching denial ........................ patched~", CapriPalette.NeonGreen);
            _sound?.Play(SoundEffect.CmdOk);
            PlayGhostFlicker();
            SubStatusText.Text = "DENIAL NEUTRALIZED // PROCEEDING";
            SubStatusText.Foreground = CapriPalette.ElectricBlue;
            await DelayAsync(420);

            AppendLog("> injecting CAPRI core ...................", CapriPalette.ElectricBlue);
            _sound?.Play(SoundEffect.StartupBoot);
            _onGlitchBurst();
            PlaySpriteReveal();
            await DelayAsync(760);

            AppendLog("> CAPRI core resident // desktop claimed", CapriPalette.GhostWhite, bold: true);
            TitleText.Text = "ACCESS GRANTED";
            SubStatusText.Text = "CAPRI ONLINE // WELCOME, OPERATOR";
            SubStatusText.Foreground = CapriPalette.NeonGreen;
            _sound?.Play(SoundEffect.WakePing);
            await DelayAsync(650);
        }
        catch (OperationCanceledException)
        {
            skipped = true;
        }

        if (_cancelledByClose) return;
        await FinishAsync(skipped);
    }

    private async Task FinishAsync(bool skipped)
    {
        if (_completed) return;
        _completed = true;

        try
        {
            if (skipped)
            {
                AppendLog("> skip accepted .......................... persistent anyway~", CapriPalette.ElectricBlue);
                _sound?.Play(SoundEffect.UiClose);
                HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(180)));
                BackdropRect.BeginAnimation(OpacityProperty, new DoubleAnimation(BackdropRect.Opacity, 0.0, TimeSpan.FromMilliseconds(220)));
                await Task.Delay(240);
            }
            else
            {
                HudPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(200)));
                BackdropRect.BeginAnimation(OpacityProperty, new DoubleAnimation(BackdropRect.Opacity, 0.0, TimeSpan.FromMilliseconds(320)));
                await Task.Delay(340);
            }

            _onCompleted();
        }
        finally
        {
            Close();
        }
    }

    private void AppendLog(string text, Brush brush, bool bold = false)
    {
        LogPanel.Children.Add(new TextBlock
        {
            Text = text,
            Foreground = brush,
            FontFamily = new FontFamily("Cascadia Code, Cascadia Mono, Consolas, monospace"),
            FontSize = 13,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            Margin = new Thickness(0, 0, 0, 3)
        });
    }

    private void StartSkipHintBlink()
    {
        var blink = new DoubleAnimation(1.0, 0.25, TimeSpan.FromMilliseconds(700))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        SkipHintText.BeginAnimation(OpacityProperty, blink);
    }

    private static DoubleAnimationUsingKeyFrames CreateDiscreteKeyFrames(params (int Ms, double Value)[] frames)
    {
        var anim = new DoubleAnimationUsingKeyFrames();
        foreach (var (ms, val) in frames)
        {
            anim.KeyFrames.Add(new DiscreteDoubleKeyFrame(val, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms))));
        }
        return anim;
    }

    private void PlayGlitchJitter(bool big)
    {
        double a = big ? 16.0 : 7.0;
        var shift = CreateDiscreteKeyFrames((35, -a), (80, a * 0.6), (120, -a * 0.35), (160, 0.0));
        StageTranslate.BeginAnimation(TranslateTransform.XProperty, shift);
    }

    private void PlayGhostFlicker()
    {
        GhostLeftImage.BeginAnimation(OpacityProperty, CreateDiscreteKeyFrames((0, 0.3), (80, 0.05), (180, 0.28), (360, 0.0)));
        GhostRightImage.BeginAnimation(OpacityProperty, CreateDiscreteKeyFrames((0, 0.3), (80, 0.05), (180, 0.28), (360, 0.0)));
        GhostLeftTransform.BeginAnimation(TranslateTransform.XProperty, CreateDiscreteKeyFrames((0, -8), (180, -3), (360, 0)));
        GhostRightTransform.BeginAnimation(TranslateTransform.XProperty, CreateDiscreteKeyFrames((0, 8), (180, 3), (360, 0)));
    }

    private void PlaySpriteReveal()
    {
        StagePlaceholderText.BeginAnimation(OpacityProperty, new DoubleAnimation(0.65, 0.0, TimeSpan.FromMilliseconds(160)));
        GhostLeftImage.BeginAnimation(OpacityProperty, CreateDiscreteKeyFrames((0, 0.35), (90, 0.08), (170, 0.32), (280, 0.10), (420, 0.20), (720, 0.0)));
        GhostRightImage.BeginAnimation(OpacityProperty, CreateDiscreteKeyFrames((0, 0.35), (90, 0.08), (170, 0.32), (280, 0.10), (420, 0.20), (720, 0.0)));
        GhostLeftTransform.BeginAnimation(TranslateTransform.XProperty, CreateDiscreteKeyFrames((0, 0), (90, -10), (280, -5), (720, 0)));
        GhostRightTransform.BeginAnimation(TranslateTransform.XProperty, CreateDiscreteKeyFrames((0, 0), (90, 10), (280, 5), (720, 0)));

        SpriteImage.BeginAnimation(OpacityProperty, CreateDiscreteKeyFrames((0, 0.0), (70, 0.9), (140, 0.25), (220, 1.0), (300, 0.45), (520, 0.85), (720, 1.0)));
        SpriteScale.BeginAnimation(ScaleTransform.ScaleXProperty, CreateDiscreteKeyFrames((0, 1.25), (200, 0.92), (450, 0.98), (720, 1.0)));
        SpriteScale.BeginAnimation(ScaleTransform.ScaleYProperty, CreateDiscreteKeyFrames((0, 0.78), (200, 1.08), (450, 1.02), (720, 1.0)));
    }
}
