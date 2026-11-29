using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace ProjectCapricorn;

public partial class MainWindow : Window, IDisposable
{
    private const double BaseSize = 256.0;
    private const double AuraPadding = 40.0;
    private const int DepartPreGlitchMs = 170;
    private const int DepartLaunchMs = 200;
    private const int ArrivePreStrikeMs = 150;
    private const int ArriveFlyMs = 200;
    private const int ArriveStabilizeMs = 190;
    private const int StartupAnimMs = 340;
    private const int ShutdownAnimMs = 300;
    private readonly SettingsService _settingsService = new();
    private readonly AutoStartService _autoStartService = new();
    private readonly AppSettings _settings;
    private SettingsWindow? _activeSettingsWindow;
    private CommandTerminalWindow? _activeTerminalWindow;

    private readonly SoundService _soundService = new();
    private readonly SpeechBubbleService _bubbleService;
    private readonly SpotifyMediaService _spotifyService = new();
    private readonly WakeWordDetector _wakeWordDetector = new();
    private readonly CommandDispatcher _commandDispatcher;
    private ISpeechRecognitionService? _speechService;
    private CancellationTokenSource? _speechCts;
    private readonly TrayIconService _trayService = new();
    private readonly ScreenGlitchService _screenGlitchService = new();
    private GlitchTrailOverlayWindow? _trailOverlay;
    private readonly DiscordRichPresenceService _discordRpcService = new();
    private readonly UpdateService _updateService = new();
    private UpdateDialogWindow? _activeUpdateDialog;
    private MusicIslandWindow? _musicIslandWindow;
    private readonly DeviceBatteryService _batteryService = new();
    private BatteryIslandWindow? _batteryIslandWindow;
    private readonly CapriPrankService _prankService = new();

    private readonly DispatcherTimer _idleTimer = new();
    private readonly DispatcherTimer _glitchTimer = new();
    private readonly DispatcherTimer _mediaPollTimer = new();
    private readonly DispatcherTimer _batteryPollTimer = new();
    private readonly DispatcherTimer _selfReminderTimer = new();
    private string? _pendingArrivalMessage;
    private string? _pendingArrivalHeader;
    private string? _pendingArrivalStatus;
    private int _pendingArrivalSeconds = 3;
    private bool _isMediaPollInFlight;
    private bool _isBatteryPollInFlight;
    private int _idleSecondsPassed;
    private int _glitchTicks;
    private bool _isDeparted;
    private bool _isAnimating;
    private bool _isShuttingDown;
    private bool _allowImmediateClose;
    private bool _isDragging;
    private Point _dragAnchor;
    private readonly DragThrowPhysics _dragPhysics = new();
    private bool _isGliding;
    private double _glideVx;
    private double _glideVy;
    private long _lastGlideTicks;
    private readonly Random _rand = new();

    public static readonly SolidColorBrush[] PaletteBrushes =
    [
        new(Color.FromRgb(0x42, 0x80, 0xf1)),
        new(Color.FromRgb(0x0f, 0xff, 0x55)),
        new(Color.FromRgb(0xfe, 0x09, 0x2b)),
        new(Color.FromRgb(0xf0, 0xf1, 0xf5)),
        new(Color.FromRgb(0x04, 0x00, 0x14))
    ];

    public static readonly SolidColorBrush[] AuraColorBrushes =
    [
        new(Color.FromRgb(0x42, 0x80, 0xf1)),
        new(Color.FromRgb(0x0f, 0xff, 0x55)),
        new(Color.FromRgb(0xfe, 0x09, 0x2b)),
        new(Color.FromRgb(0xf0, 0xf1, 0xf5))
    ];

    public static readonly string[] CharacterSpriteUris =
    [
        "Assets/Sprites/Character/1.png",
        "Assets/Sprites/Character/2.png",
        "Assets/Sprites/Character/3.png",
        "Assets/Sprites/Character/4.png",
        "Assets/Sprites/Character/5.png",
        "Assets/Sprites/Character/6.png"
    ];

    private readonly BitmapImage[] _characterBitmaps = new BitmapImage[CharacterSpriteUris.Length];
    private int _currentSpriteIndex;

    static MainWindow()
    {
        foreach (var b in PaletteBrushes) b.Freeze();
        foreach (var b in AuraColorBrushes) b.Freeze();
    }

    public MainWindow()
    {
        InitializeComponent();
        InitializeSprites();
        _settings = _settingsService.Load();
        _spotifyService.Provider = _settings.MusicProvider;
        _soundService.IsEnabled = _settings.SoundEnabled;
        _soundService.Volume = _settings.SoundVolume;
        _bubbleService = new SpeechBubbleService(_soundService);
        _commandDispatcher = new CommandDispatcher(
            _spotifyService,
            _bubbleService,
            _soundService,
            checkUpdates: CheckForUpdatesManualAsync,
            onDetailedOutput: WriteToCommandTerminal);

        ApplyScale(_settings.ScalePercent);
        Opacity = 0;

        Loaded += MainWindow_Loaded;
        LocationChanged += (_, _) => UpdateBubblePosition();
        SizeChanged += (_, _) => UpdateBubblePosition();
        Closing += MainWindow_Closing;
        Closed += MainWindow_Closed;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _bubbleService.PositionProvider = () =>
        {
            double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
            return (Left + AuraPadding, Top + AuraPadding, width, height);
        };
        UpdateBubblePosition();

        _trayService.Initialize(this);
        _trayService.LeftClicked += () => Dispatcher.Invoke(ToggleOrBringCapri);
        _trayService.RightClicked += () => Dispatcher.Invoke(OpenSettingsWindow);

        _idleTimer.Interval = TimeSpan.FromSeconds(1);
        _idleTimer.Tick += IdleTimer_Tick;
        _idleTimer.Start();

        _glitchTimer.Interval = TimeSpan.FromMilliseconds(50);
        _glitchTimer.Tick += GlitchTimer_Tick;
        _glitchTimer.Start();

        _screenGlitchService.SetTargetMonitorBounds(GetGlitchTargetBounds());
        _screenGlitchService.SetLevel(_settings.ScreenGlitchLevel);
        _trailOverlay = new GlitchTrailOverlayWindow();
        _trailOverlay.SyncBounds(GetGlitchTargetBounds());
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);

        _musicIslandWindow = new MusicIslandWindow(_spotifyService, _soundService);
        _mediaPollTimer.Interval = TimeSpan.FromSeconds(1);
        _mediaPollTimer.Tick += (_, _) => _ = RefreshMediaStateAsync();
        _discordRpcService.SetEnabled(_settings.DiscordRpcEnabled);
        UpdateMediaPollingState();

        _batteryIslandWindow = new BatteryIslandWindow();
        _batteryPollTimer.Interval = TimeSpan.FromSeconds(30);
        _batteryPollTimer.Tick += (_, _) => _ = RefreshBatteryStateAsync();
        UpdateBatteryPollingState();

        _selfReminderTimer.Tick += SelfReminderTimer_Tick;
        ScheduleNextSelfReminder();

        PlayStartupMaterializeAnimation();

        StartSpeechRecognition(_settings.SpeechEngine);
        _ = CheckForUpdatesOnStartupAsync();
    }
    private void OnSpeechRecognized(string rawText)
    {
        if (!_wakeWordDetector.ProcessInput(rawText, out string? commandText, out bool isWakeTriggered))
        {
            if (_commandDispatcher.HasPendingSelection)
            {
                string trimmedRaw = rawText.Trim();
                if (!string.IsNullOrEmpty(trimmedRaw) &&
                    !(Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished))
                {
                    Dispatcher.BeginInvoke(() =>
                    {
                        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                        if (_commandDispatcher.TryHandlePendingSelectionInput(trimmedRaw))
                        {
                            ResetIdleTimer();
                            ScheduleNextSelfReminder();
                        }
                    });
                }
            }
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;

        Dispatcher.BeginInvoke(() =>
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            ResetIdleTimer();
            ScheduleNextSelfReminder();
            if (_isDeparted)
            {
                ArriveWithLightning();
            }

            if (isWakeTriggered && string.IsNullOrEmpty(commandText))
            {
                _soundService.Play(SoundEffect.WakePing);
                _bubbleService.Show(CapriPhrases.Listening, "[CAPRI//LISTEN]", "ACTIVE", 5);
            }
            else if (!string.IsNullOrEmpty(commandText))
            {
                _commandDispatcher.Execute(commandText);
            }
        });
    }

    private void IdleTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || _isAnimating || _commandDispatcher.HasPendingSelection) return;

        _idleSecondsPassed++;
        if (_idleSecondsPassed >= _settings.IdleTimeoutSeconds)
        {
            DepartWithLightning();
        }
    }

    private void ResetIdleTimer()
    {
        _idleSecondsPassed = 0;
    }

    public void DepartWithLightning()
    {
        if (_isDeparted || _isAnimating) return;
        StopGlide();
        _isAnimating = true;
        _bubbleService.Close();

        ChangeToRandomSprite();
        SplitAura(spreadMultiplier: 2.8, opacity: 0.75);
        _soundService.Play(SoundEffect.GlitchBurst);

        // Фаза 1: Дестабилизация и срыв контура
        var glitchX = new DoubleAnimationUsingKeyFrames();
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(14, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartPreGlitchMs))));

        var preScaleX = new DoubleAnimationUsingKeyFrames();
        preScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        preScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        preScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartPreGlitchMs))));

        var glitchOp = new DoubleAnimationUsingKeyFrames();
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(DepartPreGlitchMs))));

        glitchOp.Completed += (_, _) => LaunchDepartureBolt();

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, preScaleX);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void LaunchDepartureBolt()
    {
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double cx = Left + AuraPadding + (width / 2.0);
        double cy = Top + AuraPadding + (height / 2.0);

        var monitor = GetSelectedMonitor();
        Point edgePoint = FindNearestEdge(cx, cy, monitor.WorkAreaDip);
        double edgeLeft = edgePoint.X - AuraPadding - (width / 2.0);
        double edgeTop = edgePoint.Y - AuraPadding - (height / 2.0);

        _soundService.Play(SoundEffect.DepartLightning);
        _screenGlitchService.TriggerBurst(ScreenGlitchLevel.Strong, 240);
        LightningOverlayWindow.StrikeCinematic(
            new Point(cx, cy),
            edgePoint,
            showLockOnReticle: false,
            preStrikeMs: 0,
            strikeMs: 340,
            shockwaveRadius: 110 * scale,
            shockwaveOrigin: new Point(cx, cy),
            targetBounds: monitor.WorkAreaDip);

        var launchEase = new ExponentialEase { EasingMode = EasingMode.EaseIn };
        var leftAnim = new DoubleAnimation(Left, edgeLeft, TimeSpan.FromMilliseconds(DepartLaunchMs)) { EasingFunction = launchEase };
        var topAnim = new DoubleAnimation(Top, edgeTop, TimeSpan.FromMilliseconds(DepartLaunchMs)) { EasingFunction = launchEase };
        var fadeAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(DepartLaunchMs));
        var scaleXAnim = new DoubleAnimation(1.0, 0.12, TimeSpan.FromMilliseconds(DepartLaunchMs));
        var scaleYAnim = new DoubleAnimation(1.0, 0.12, TimeSpan.FromMilliseconds(DepartLaunchMs));

        fadeAnim.Completed += (_, _) =>
        {
            _isDeparted = true;
            _isAnimating = false;
            Visibility = Visibility.Hidden;
            GlitchCanvas.Children.Clear();
            _wakeWordDetector.Reset();
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);
            ResetCharacterTransforms();
        };

        BeginAnimation(LeftProperty, leftAnim);
        BeginAnimation(TopProperty, topAnim);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
        BeginAnimation(OpacityProperty, fadeAnim);
    }
    public void ArriveWithLightning(
        string? arrivalMessage = null,
        string? header = null,
        string? status = null,
        int displaySeconds = 3)
    {
        if (!_isDeparted && !_isAnimating)
        {
            ResetIdleTimer();
            if (!string.IsNullOrEmpty(arrivalMessage))
            {
                _bubbleService.Show(arrivalMessage, header ?? "[CAPRI//ONLINE]", status ?? "READY", displaySeconds);
            }
            return;
        }
        if (_isAnimating) return;
        _isAnimating = true;
        _pendingArrivalMessage = arrivalMessage;
        _pendingArrivalHeader = header;
        _pendingArrivalStatus = status;
        _pendingArrivalSeconds = displaySeconds;
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double totalWidth = width + (AuraPadding * 2.0);
        double totalHeight = height + (AuraPadding * 2.0);

        var monitor = GetSelectedMonitor();
        var work = monitor.WorkAreaDip;
        double minX = work.Left + 40;
        double maxX = Math.Max(minX, work.Right - totalWidth - 40);
        double minY = work.Top + 40;
        double maxY = Math.Max(minY, work.Bottom - totalHeight - 40);

        double targetLeft = minX + (_rand.NextDouble() * (maxX - minX));
        double targetTop = minY + (_rand.NextDouble() * (maxY - minY));
        Point targetCenter = new(targetLeft + AuraPadding + (width / 2.0), targetTop + AuraPadding + (height / 2.0));

        Point startPoint = FindNearestEdge(targetCenter.X, targetCenter.Y, work);
        double startLeft = startPoint.X - AuraPadding - (width / 2.0);
        double startTop = startPoint.Y - AuraPadding - (height / 2.0);

        Left = startLeft;
        Top = startTop;
        Opacity = 0;
        Visibility = Visibility.Visible;

        ChangeToRandomSprite();
        ResetCharacterTransforms();
        SplitAura(spreadMultiplier: 3.0, opacity: 0.75);
        _soundService.Play(SoundEffect.GlitchBurst);

        // Фаза 1 (наведение прицела) -> Фаза 2 (удар молнии и влёт)
        LightningOverlayWindow.StrikeCinematic(
            startPoint,
            targetCenter,
            showLockOnReticle: true,
            preStrikeMs: ArrivePreStrikeMs,
            strikeMs: 360,
            shockwaveRadius: 130 * scale,
            shockwaveOrigin: targetCenter,
            onStrikeStart: () =>
            {
                _soundService.Play(SoundEffect.ArriveLightning);
                _screenGlitchService.TriggerBurst(ScreenGlitchLevel.Horrible, 220);

                var flyEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
                var leftAnim = new DoubleAnimation(startLeft, targetLeft, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var topAnim = new DoubleAnimation(startTop, targetTop, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var opAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ArriveFlyMs));

                opAnim.Completed += (_, _) => StabilizeArrival(targetLeft, targetTop);

                BeginAnimation(LeftProperty, leftAnim);
                BeginAnimation(TopProperty, topAnim);
                BeginAnimation(OpacityProperty, opAnim);
            },
            targetBounds: work);
    }

    private void StabilizeArrival(double targetLeft, double targetTop)
    {
        Left = targetLeft;
        Top = targetTop;
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        ChangeToRandomSprite();
        JitterAura();

        // Фаза 3: Ударное приземление и стабилизация контура
        var glitchX = new DoubleAnimationUsingKeyFrames();
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(75))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(125))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ArriveStabilizeMs))));

        var glitchScaleX = new DoubleAnimationUsingKeyFrames();
        glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.86, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(45))));
        glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105))));
        glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ArriveStabilizeMs))));

        var glitchScaleY = new DoubleAnimationUsingKeyFrames();
        glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.18, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(45))));
        glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.90, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(105))));
        glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ArriveStabilizeMs))));

        var glitchOp = new DoubleAnimationUsingKeyFrames();
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(35))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.65, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(135))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ArriveStabilizeMs))));

        glitchOp.Completed += (_, _) =>
        {
            ResetCharacterTransforms();
            _isDeparted = false;
            _isAnimating = false;
            UpdateBubblePosition();
            string message = _pendingArrivalMessage ?? CapriPhrases.ArriveOnline;
            string header = _pendingArrivalHeader ?? "[CAPRI//ONLINE]";
            string status = _pendingArrivalStatus ?? "READY";
            int seconds = _pendingArrivalMessage != null ? _pendingArrivalSeconds : 3;
            _pendingArrivalMessage = null;
            _pendingArrivalHeader = null;
            _pendingArrivalStatus = null;
            _bubbleService.Show(message, header, status, seconds);
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, glitchScaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, glitchScaleY);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void PlayStartupMaterializeAnimation()
    {
        _isAnimating = true;
        SplitAura(spreadMultiplier: 2.4, opacity: 0.75);
        _soundService.Play(SoundEffect.StartupBoot);

        var scaleX = new DoubleAnimationUsingKeyFrames();
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.35, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.88, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(210))));
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(StartupAnimMs))));

        var scaleY = new DoubleAnimationUsingKeyFrames();
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.04, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.15, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.94, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(210))));
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(StartupAnimMs))));

        var shiftX = new DoubleAnimationUsingKeyFrames();
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(50))));
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(230))));
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(StartupAnimMs))));

        var opacityAnim = new DoubleAnimationUsingKeyFrames();
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(55))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.20, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(195))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.65, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(StartupAnimMs))));

        opacityAnim.Completed += (_, _) =>
        {
            if (_isShuttingDown) return;
            ResetCharacterTransforms();
            JitterAura();
            _isAnimating = false;
            ResetIdleTimer();
            _bubbleService.Show(CapriPhrases.BootOnline, "[CAPRI//BOOT]", "ONLINE", 3);
        };

        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, shiftX);
        BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void ResetCharacterTransforms()
    {
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        CharacterScale.ScaleX = 1.0;
        CharacterScale.ScaleY = 1.0;
        CharacterTranslate.X = 0;
    }

    private void SplitAura(double spreadMultiplier, double opacity)
    {
        double scale = (CharacterImage.Width > 0 ? (CharacterImage.Width / BaseSize) : 1.0) * spreadMultiplier;
        AuraTransform1.X = -10 * scale;
        AuraTransform1.Y = _rand.Next(-4, 5) * scale;
        AuraLayer1.Opacity = opacity;
        AuraLayer1.Fill = AuraColorBrushes[2]; // Hazard Red

        AuraTransform2.X = 10 * scale;
        AuraTransform2.Y = _rand.Next(-4, 5) * scale;
        AuraLayer2.Opacity = opacity;
        AuraLayer2.Fill = AuraColorBrushes[0]; // Electric Blue

        AuraTransform3.X = _rand.Next(-5, 6) * scale;
        AuraTransform3.Y = -10 * scale;
        AuraLayer3.Opacity = opacity * 0.85;
        AuraLayer3.Fill = AuraColorBrushes[1]; // Neon Green
    }

    private static Point FindNearestEdge(double x, double y, Rect work)
    {
        double distTop = Math.Abs(y - work.Top);
        double distBottom = Math.Abs(work.Bottom - y);
        double distLeft = Math.Abs(x - work.Left);
        double distRight = Math.Abs(work.Right - x);

        double min = Math.Min(Math.Min(distTop, distBottom), Math.Min(distLeft, distRight));
        if (min == distTop) return new Point(x, work.Top);
        if (min == distBottom) return new Point(x, work.Bottom);
        if (min == distLeft) return new Point(work.Left, y);
        return new Point(work.Right, y);
    }
    private void ToggleOrBringCapri()
    {
        if (_isDeparted) ArriveWithLightning();
        else DepartWithLightning();
    }

    private void OpenSettingsWindow()
    {
        if (_activeSettingsWindow != null && _activeSettingsWindow.IsLoaded)
        {
            if (_activeSettingsWindow.WindowState == WindowState.Minimized)
            {
                _activeSettingsWindow.WindowState = WindowState.Normal;
            }
            _activeSettingsWindow.Activate();
            return;
        }

        _activeSettingsWindow = new SettingsWindow(
            _settings.ScalePercent,
            _settings.IdleTimeoutSeconds,
            _settings.ScreenGlitchLevel,
            _settings.SpeechEngine,
            _settings.SoundEnabled,
            _settings.SoundVolume,
            _settings.DiscordRpcEnabled,
            OnScaleChanged,
            OnTimeoutChanged,
            OnGlitchLevelChanged,
            OnSpeechEngineChanged,
            OnSoundSettingsChanged,
            OnDiscordRpcChanged,
            _soundService,
            _settings.AutoCheckUpdates,
            OnAutoCheckUpdatesChanged,
            CheckForUpdatesManualAsync,
            _settings.MicrophoneDeviceName,
            OnMicrophoneChanged,
            _settings.SelectedMonitorDeviceName,
            OnMonitorChanged,
            _settings.EffectsOnSelectedMonitorOnly,
            OnEffectsOnSelectedMonitorOnlyChanged,
            _autoStartService.IsEnabled(),
            OnAutoStartChanged,
            OpenCommandTerminalWindow,
            ShutdownWithAnimation,
            DiscordPresenceOptions.FromSettings(_settings),
            OnDiscordOptionsChanged,
            _settings.MusicIslandEnabled,
            OnMusicIslandChanged,
            _settings.BatteryIslandEnabled,
            _settings.BatteryLowThresholdPercent,
            OnBatteryIslandChanged,
            _settings.IslandsTransparent,
            OnIslandsTransparentChanged,
            _settings.WindowsTransparent,
            OnWindowsTransparentChanged,
            _settings.MusicProvider,
            OnMusicProviderChanged,
            _settings.SelfReminderEnabled,
            _settings.SelfReminderMinMinutes,
            _settings.SelfReminderMaxMinutes,
            OnSelfReminderChanged,
            _prankService);
        _activeSettingsWindow.Closed += (_, _) => _activeSettingsWindow = null;
        _activeSettingsWindow.Show();
        _activeSettingsWindow.Activate();
    }

    private bool OnAutoStartChanged(bool enabled)
    {
        if (_autoStartService.TrySetEnabled(enabled, out string? errorMessage))
        {
            return true;
        }

        _soundService.Play(SoundEffect.CmdError);
        _bubbleService.Show(CapriPhrases.AutoStartError(errorMessage), "[SYS::ERROR]", "FAILED", 4);
        return false;
    }

    private void OpenCommandTerminalWindow()
    {
        if (_activeTerminalWindow != null && _activeTerminalWindow.IsLoaded)
        {
            if (_activeTerminalWindow.WindowState == WindowState.Minimized)
            {
                _activeTerminalWindow.WindowState = WindowState.Normal;
            }
            _activeTerminalWindow.Activate();
            return;
        }

        _activeTerminalWindow = new CommandTerminalWindow(ExecuteTerminalCommand, _soundService);
        _activeTerminalWindow.Closed += (_, _) => _activeTerminalWindow = null;
        _activeTerminalWindow.Show();
        _activeTerminalWindow.Activate();
    }

    private bool ExecuteTerminalCommand(string rawCommand)
    {
        ResetIdleTimer();
        ScheduleNextSelfReminder();
        if (_isDeparted)
        {
            ArriveWithLightning();
        }

        string commandToExecute = rawCommand.Trim();
        if (_wakeWordDetector.ProcessInput(commandToExecute, out string? extracted, out _)
            && !string.IsNullOrWhiteSpace(extracted))
        {
            commandToExecute = extracted;
        }

        return _commandDispatcher.Execute(commandToExecute);
    }

    private void WriteToCommandTerminal(string text)
    {
        Dispatcher.Invoke(() =>
        {
            OpenCommandTerminalWindow();
            _activeTerminalWindow?.AppendOutput(text);
        });
    }

    private void OnAutoCheckUpdatesChanged(bool enabled)
    {
        _settings.AutoCheckUpdates = enabled;
        _settingsService.Save(_settings);
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
#if !DEBUG
        if (!UpdateService.ShouldAutoCheck(_settings, DateTime.UtcNow)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            var update = await _updateService.CheckForUpdatesAsync(App.AppVersion, _settings.SkippedUpdateVersion);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _settingsService.Save(_settings);
            if (update != null && !Dispatcher.HasShutdownStarted)
            {
                Dispatcher.Invoke(() => ShowUpdateDialog(update));
            }
        }
        catch
        {
            // Фоновая проверка при старте не должна мешать работе приложения
        }
#else
        await Task.CompletedTask;
#endif
    }

    private async Task<string> CheckForUpdatesManualAsync()
    {
        try
        {
            var update = await _updateService.CheckForUpdatesAsync(App.AppVersion, _settings.SkippedUpdateVersion, ignoreSkipped: true);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _settingsService.Save(_settings);
            if (update == null) return CapriPhrases.UpdateLatestVersion;

            ShowUpdateDialog(update);
            return CapriPhrases.UpdateFound(update.TagName);
        }
        catch
        {
            return CapriPhrases.UpdateCheckFailed;
        }
    }

    private void ShowUpdateDialog(UpdateInfo update)
    {
        if (_activeUpdateDialog != null && _activeUpdateDialog.IsLoaded)
        {
            _activeUpdateDialog.Activate();
            return;
        }

        _activeUpdateDialog = new UpdateDialogWindow(
            update,
            _updateService,
            skipped =>
            {
                _settings.SkippedUpdateVersion = skipped;
                _settingsService.Save(_settings);
            },
            beforeShutdown: () =>
            {
                _allowImmediateClose = true;
                _activeSettingsWindow?.Close();
                _activeTerminalWindow?.Close();
                _trayService.Dispose();
            },
            _soundService);
        _activeUpdateDialog.Closed += (_, _) => _activeUpdateDialog = null;
        _activeUpdateDialog.Show();
        _activeUpdateDialog.Activate();
    }

    private void UpdateBubblePosition()
    {
        if (_isDeparted) return;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        _bubbleService.UpdatePosition(Left + AuraPadding, Top + AuraPadding, width, height);
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowImmediateClose) return;
        e.Cancel = true;
        ShutdownWithAnimation();
    }

    private void ShutdownWithAnimation()
    {
        if (_isShuttingDown) return;
        StopGlide();
        _isShuttingDown = true;
        _isAnimating = true;

        _idleTimer.Stop();
        _glitchTimer.Stop();
        _selfReminderTimer.Stop();
        _prankService.RestoreAll();
        _activeSettingsWindow?.Close();
        _activeTerminalWindow?.Close();
        _activeUpdateDialog?.Close();
        _musicIslandWindow?.Close();
        _batteryIslandWindow?.Close();
        _trailOverlay?.Close();
        _bubbleService.Close();

        if (_isDeparted || Visibility != Visibility.Visible)
        {
            _allowImmediateClose = true;
            Application.Current.Shutdown();
            return;
        }

        SplitAura(spreadMultiplier: 3.0, opacity: 0.85);
        _soundService.Play(SoundEffect.ShutdownPowerOff);

        var scaleX = new DoubleAnimationUsingKeyFrames();
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.45, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85))));
        scaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ShutdownAnimMs))));

        var scaleY = new DoubleAnimationUsingKeyFrames();
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.06, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(85))));
        scaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ShutdownAnimMs))));

        var shiftX = new DoubleAnimationUsingKeyFrames();
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(45))));
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-14, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        shiftX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ShutdownAnimMs))));

        var opacityAnim = new DoubleAnimationUsingKeyFrames();
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
        opacityAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ShutdownAnimMs))));

        opacityAnim.Completed += (_, _) =>
        {
            _allowImmediateClose = true;
            Application.Current.Shutdown();
        };

        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, shiftX);
        BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        StopGlide();
        _activeUpdateDialog?.Close();
        _musicIslandWindow?.Close();
        _batteryIslandWindow?.Close();
        _trailOverlay?.Close();
        _idleTimer.Stop();
        _glitchTimer.Stop();
        _selfReminderTimer.Stop();
        _prankService.Dispose();
        _mediaPollTimer.Stop();
        _batteryPollTimer.Stop();

        var speechService = _speechService;
        _speechService = null;
        if (speechService != null)
        {
            speechService.SpeechRecognized -= OnSpeechRecognized;
            speechService.StatusReported -= OnSpeechStatusReported;
        }

        Dispose();

        if (speechService != null)
        {
            _ = Task.Run(() =>
            {
                try { speechService.Dispose(); } catch { }
            });
        }

        _bubbleService.Close();
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _discordRpcService.Dispose();
        _screenGlitchService.Dispose();
        _trayService.Dispose();
        _soundService.Dispose();
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        _speechCts = null;
        GC.SuppressFinalize(this);
    }
    private void ApplyScale(double scalePercent)
    {
        double newSize = BaseSize * (scalePercent / 100.0);

        if (IsLoaded && ActualWidth > 0 && ActualHeight > 0)
        {
            double centerX = Left + (ActualWidth / 2.0);
            double centerY = Top + (ActualHeight / 2.0);

            UpdateElementSizes(newSize);

            double totalSize = newSize + (AuraPadding * 2.0);
            Left = centerX - (totalSize / 2.0);
            Top = centerY - (totalSize / 2.0);
        }
        else
        {
            UpdateElementSizes(newSize);
        }

        UpdateBubblePosition();
    }

    private void UpdateElementSizes(double newSize)
    {
        CharacterContainer.Width = newSize;
        CharacterContainer.Height = newSize;
        CharacterImage.Width = newSize;
        CharacterImage.Height = newSize;
        AuraLayer1.Width = newSize;
        AuraLayer1.Height = newSize;
        AuraLayer2.Width = newSize;
        AuraLayer2.Height = newSize;
        AuraLayer3.Width = newSize;
        AuraLayer3.Height = newSize;
        GlitchCanvas.Width = newSize;
        GlitchCanvas.Height = newSize;
    }

    private void OnScaleChanged(double scalePercent)
    {
        _settings.ScalePercent = scalePercent;
        ApplyScale(scalePercent);
        _settingsService.Save(_settings);
        ResetIdleTimer();
    }

    private void OnTimeoutChanged(int timeoutSeconds)
    {
        _settings.IdleTimeoutSeconds = timeoutSeconds;
        _settingsService.Save(_settings);
        ResetIdleTimer();
    }

    private void OnSelfReminderChanged(bool enabled, int minMinutes, int maxMinutes)
    {
        int clampedMin = Math.Clamp(minMinutes, 1, 180);
        int clampedMax = Math.Clamp(maxMinutes, clampedMin, 180);
        _settings.SelfReminderEnabled = enabled;
        _settings.SelfReminderMinMinutes = clampedMin;
        _settings.SelfReminderMaxMinutes = clampedMax;
        _settingsService.Save(_settings);
        ScheduleNextSelfReminder();
    }

    private void ScheduleNextSelfReminder()
    {
        _selfReminderTimer.Stop();
        if (!_settings.SelfReminderEnabled || _isShuttingDown) return;

        int minMin = Math.Clamp(_settings.SelfReminderMinMinutes, 1, 180);
        int maxMin = Math.Clamp(_settings.SelfReminderMaxMinutes, minMin, 180);
        int delaySeconds = _rand.Next(minMin * 60, (maxMin * 60) + 1);
        _selfReminderTimer.Interval = TimeSpan.FromSeconds(delaySeconds);
        _selfReminderTimer.Start();
    }

    private void SelfReminderTimer_Tick(object? sender, EventArgs e)
    {
        _selfReminderTimer.Stop();
        if (_isShuttingDown || !_settings.SelfReminderEnabled) return;

        if (_isAnimating || _commandDispatcher.HasPendingSelection)
        {
            _selfReminderTimer.Interval = TimeSpan.FromSeconds(10);
            _selfReminderTimer.Start();
            return;
        }

        string? monitorDeviceName = GetSelectedMonitor().DeviceName;
        if (_prankService.TryTriggerRandomPrank(monitorDeviceName, out PrankTriggerResult prankResult))
        {
            string prankPhrase = CapriPhrases.GetPrankPhrase(prankResult.Type, _rand);
            ArriveWithLightning(prankPhrase, "[CAPRI//PRANK]", "TRICK", 5);
        }
        else
        {
            string phrase = CapriPhrases.SelfReminderPhrases[_rand.Next(CapriPhrases.SelfReminderPhrases.Length)];
            ArriveWithLightning(phrase, "[CAPRI//REMIND]", "PING", 5);
        }

        ScheduleNextSelfReminder();
    }

    private void OnGlitchLevelChanged(ScreenGlitchLevel glitchLevel)
    {
        _settings.ScreenGlitchLevel = glitchLevel;
        _settingsService.Save(_settings);
        _screenGlitchService.SetLevel(glitchLevel);
    }

    private void OnSpeechEngineChanged(SpeechRecognitionEngine engine)
    {
        if (_settings.SpeechEngine == engine) return;
        _settings.SpeechEngine = engine;
        _settingsService.Save(_settings);
        StartSpeechRecognition(engine);
        _ = RefreshMediaStateAsync();
    }

    private void OnMicrophoneChanged(string? deviceName)
    {
        if (string.Equals(_settings.MicrophoneDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.MicrophoneDeviceName = deviceName;
        _settingsService.Save(_settings);
        StartSpeechRecognition(_settings.SpeechEngine);
    }

    private void OnMonitorChanged(string? deviceName)
    {
        if (string.Equals(_settings.SelectedMonitorDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.SelectedMonitorDeviceName = deviceName;
        _settingsService.Save(_settings);
        _screenGlitchService.SetTargetMonitorBounds(GetGlitchTargetBounds());
        _trailOverlay?.SyncBounds(GetGlitchTargetBounds());
        _musicIslandWindow?.UpdatePosition(_settings.SelectedMonitorDeviceName);
        _batteryIslandWindow?.UpdatePosition(_settings.SelectedMonitorDeviceName);

        if (!_isDeparted && !_isAnimating)
        {
            var work = GetSelectedMonitor().WorkAreaDip;
            double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
            double totalW = width + (AuraPadding * 2.0);
            double totalH = height + (AuraPadding * 2.0);
            Left = work.Left + Math.Max(40, (work.Width - totalW) / 2.0);
            Top = work.Top + Math.Max(40, (work.Height - totalH) / 2.0);
            UpdateBubblePosition();
        }
    }

    private void OnEffectsOnSelectedMonitorOnlyChanged(bool onlySelected)
    {
        _settings.EffectsOnSelectedMonitorOnly = onlySelected;
        _settingsService.Save(_settings);
        _screenGlitchService.SetTargetMonitorBounds(GetGlitchTargetBounds());
        _trailOverlay?.SyncBounds(GetGlitchTargetBounds());
    }

    private DisplayMonitorInfo GetSelectedMonitor() =>
        DisplayMonitorHelper.ResolveMonitor(_settings.SelectedMonitorDeviceName);

    private Rect? GetGlitchTargetBounds() =>
        _settings.EffectsOnSelectedMonitorOnly ? GetSelectedMonitor().BoundsDip : null;

    private void OnSoundSettingsChanged(bool enabled, double volume)
    {
        _settings.SoundEnabled = enabled;
        _settings.SoundVolume = volume;
        _soundService.IsEnabled = enabled;
        _soundService.Volume = volume;
        _settingsService.Save(_settings);
    }

    private void OnDiscordRpcChanged(bool enabled)
    {
        _settings.DiscordRpcEnabled = enabled;
        _settingsService.Save(_settings);
        _discordRpcService.SetEnabled(enabled);
        UpdateMediaPollingState();
    }

    private void OnMusicIslandChanged(bool enabled)
    {
        _settings.MusicIslandEnabled = enabled;
        _settingsService.Save(_settings);
        if (!enabled)
        {
            _musicIslandWindow?.HideIsland();
        }
        UpdateMediaPollingState();
    }

    private void OnMusicProviderChanged(MusicProvider provider)
    {
        _settings.MusicProvider = provider;
        _spotifyService.Provider = provider;
        _settingsService.Save(_settings);
        if (_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled)
        {
            _ = RefreshMediaStateAsync();
        }
    }

    private void OnBatteryIslandChanged(bool enabled, int thresholdPercent)
    {
        _settings.BatteryIslandEnabled = enabled;
        _settings.BatteryLowThresholdPercent = thresholdPercent;
        _settingsService.Save(_settings);
        if (!enabled)
        {
            _batteryIslandWindow?.HideIsland();
        }
        UpdateBatteryPollingState();
    }

    private void OnIslandsTransparentChanged(bool transparent)
    {
        _settings.IslandsTransparent = transparent;
        _settingsService.Save(_settings);
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void OnWindowsTransparentChanged(bool transparent)
    {
        _settings.WindowsTransparent = transparent;
        _settingsService.Save(_settings);
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void UpdateBatteryPollingState()
    {
        if (_settings.BatteryIslandEnabled)
        {
            if (!_batteryPollTimer.IsEnabled) _batteryPollTimer.Start();
            _ = RefreshBatteryStateAsync();
        }
        else
        {
            _batteryPollTimer.Stop();
        }
    }

    private async Task RefreshBatteryStateAsync()
    {
        if (_isBatteryPollInFlight || !_settings.BatteryIslandEnabled) return;
        _isBatteryPollInFlight = true;
        try
        {
            var devices = await _batteryService.GetConnectedDevicesAsync(_settings.BatteryLowThresholdPercent);
            if (_settings.BatteryIslandEnabled)
            {
                _batteryIslandWindow?.UpdateDevices(devices, _settings.SelectedMonitorDeviceName);
            }
            else
            {
                _batteryIslandWindow?.HideIsland();
            }
        }
        finally
        {
            _isBatteryPollInFlight = false;
        }
    }

    private void UpdateMediaPollingState()
    {
        if (_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled)
        {
            if (!_mediaPollTimer.IsEnabled) _mediaPollTimer.Start();
            _ = RefreshMediaStateAsync();
        }
        else
        {
            _mediaPollTimer.Stop();
        }
    }

    private void OnDiscordOptionsChanged(DiscordPresenceOptions options)
    {
        _settings.DiscordShowTrack = options.ShowTrack;
        _settings.DiscordShowTimestamps = options.ShowTimestamps;
        _settings.DiscordShowSpeechEngine = options.ShowSpeechEngine;
        _settings.DiscordShowVersion = options.ShowVersion;
        _settings.DiscordShowDownloadButton = options.ShowDownloadButton;
        _settings.DiscordShowAssets = options.ShowAssets;
        _settingsService.Save(_settings);

        if (_settings.DiscordRpcEnabled)
        {
            _ = RefreshMediaStateAsync();
        }
    }

    private async Task RefreshMediaStateAsync()
    {
        if (_isMediaPollInFlight || (!_settings.DiscordRpcEnabled && !_settings.MusicIslandEnabled)) return;
        _isMediaPollInFlight = true;
        try
        {
            SpotifyTrackInfo? track = await _spotifyService.GetCurrentTrackAsync();
            if (_settings.DiscordRpcEnabled)
            {
                _discordRpcService.UpdatePresence(
                    track,
                    _settings.SpeechEngine,
                    App.AppVersion,
                    DiscordPresenceOptions.FromSettings(_settings));
            }

            if (_settings.MusicIslandEnabled)
            {
                _musicIslandWindow?.UpdateTrack(track, _settings.SelectedMonitorDeviceName);
            }
            else
            {
                _musicIslandWindow?.HideIsland();
            }
        }
        finally
        {
            _isMediaPollInFlight = false;
        }
    }

    private void OnSpeechStatusReported(string msg, string status)
    {
        _bubbleService.Show(msg, "[CAPRI//VOICE]", status, 3);
    }

    private void StartSpeechRecognition(SpeechRecognitionEngine engine)
    {
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        if (_speechService != null)
        {
            _speechService.SpeechRecognized -= OnSpeechRecognized;
            _speechService.StatusReported -= OnSpeechStatusReported;
            _speechService.Dispose();
            _speechService = null;
        }

        _speechCts = new CancellationTokenSource();
        CancellationToken ct = _speechCts.Token;

        int deviceNumber = AudioDeviceHelper.ResolveDeviceIndex(_settings.MicrophoneDeviceName);
        ISpeechRecognitionService service = engine switch
        {
            SpeechRecognitionEngine.Whisper => new WhisperSpeechRecognitionService(deviceNumber),
            SpeechRecognitionEngine.Sherpa => new SherpaSpeechRecognitionService(deviceNumber),
            _ => new VoskSpeechRecognitionService(deviceNumber)
        };

        service.StatusReported += OnSpeechStatusReported;
        service.SpeechRecognized += OnSpeechRecognized;
        _speechService = service;

        _ = Task.Run(async () =>
        {
            try { await service.InitializeAndStartAsync(ct); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _bubbleService.Show(CapriPhrases.VoiceModuleError(ex.Message), "[CAPRI//ERROR]", "FAIL", 4); }
        }, ct);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopGlide();
        ResetIdleTimer();
        ScheduleNextSelfReminder();
        if (e.ChangedButton == MouseButton.Left && !_isAnimating)
        {
            _isDragging = true;
            _dragAnchor = e.GetPosition(this);
            _dragPhysics.Reset();
            _trailOverlay?.ResetChain();
            CaptureMouse();
        }
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        EndDrag();
    }

    private void Window_LostMouseCapture(object sender, MouseEventArgs e)
    {
        EndDrag();
    }

    private void EndDrag()
    {
        if (!_isDragging) return;
        _isDragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        UpdateBubblePosition();

        if (!_isAnimating && !_isDeparted && !_isShuttingDown)
        {
            (double vx, double vy) = _dragPhysics.ComputeReleaseVelocity(Stopwatch.GetTimestamp());
            if (vx != 0.0 || vy != 0.0)
            {
                StartGlide(vx, vy);
            }
        }
    }

    private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ResetIdleTimer();
        OpenSettingsWindow();
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        ResetIdleTimer();
        if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
        {
            Point current = e.GetPosition(this);
            double dx = current.X - _dragAnchor.X;
            double dy = current.Y - _dragAnchor.Y;
            Left += dx;
            Top += dy;
            _dragPhysics.RecordDragDelta(dx, dy, Stopwatch.GetTimestamp());
            EmitCharacterTrail(isThrowGlide: false);
            UpdateBubblePosition();
        }
    }

    private void StartGlide(double vx, double vy)
    {
        _glideVx = vx;
        _glideVy = vy;
        _lastGlideTicks = Stopwatch.GetTimestamp();
        if (_isGliding) return;

        _isGliding = true;
        CompositionTarget.Rendering += OnGlideRendering;
    }

    private void StopGlide()
    {
        if (!_isGliding) return;
        _isGliding = false;
        _trailOverlay?.ResetChain();
        CompositionTarget.Rendering -= OnGlideRendering;
    }

    private void OnGlideRendering(object? sender, EventArgs e)
    {
        if (!_isGliding || _isAnimating || _isDeparted || _isShuttingDown)
        {
            StopGlide();
            return;
        }

        long nowTicks = Stopwatch.GetTimestamp();
        double dt = Math.Min(0.05, Math.Max(0.0, (nowTicks - _lastGlideTicks) / (double)Stopwatch.Frequency));
        _lastGlideTicks = nowTicks;

        double left = Left;
        double top = Top;
        bool moving = DragThrowPhysics.StepGlide(ref left, ref top, ref _glideVx, ref _glideVy, dt);
        Left = left;
        Top = top;
        EmitCharacterTrail(isThrowGlide: true, _glideVx, _glideVy);
        UpdateBubblePosition();
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        var charBounds = new Rect(Left + AuraPadding, Top + AuraPadding, width, height);
        var work = GetSelectedMonitor().WorkAreaDip;

        if (DragThrowPhysics.IsApproachingEdge(charBounds, work, _glideVx, _glideVy))
        {
            StopGlide();
            EvadeEdgeWithTeleport();
            return;
        }

        if (!moving)
        {
            StopGlide();
        }
    }

    private void EmitCharacterTrail(bool isThrowGlide, double vx = 0, double vy = 0)
    {
        if (_trailOverlay == null || _isDeparted || _isShuttingDown) return;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        _trailOverlay.EmitTrail(
            new Point(Left + AuraPadding, Top + AuraPadding),
            width,
            height,
            CharacterImage.Source,
            isThrowGlide,
            vx,
            vy);
    }

    private void EvadeEdgeWithTeleport()
    {
        if (_isAnimating || _isDeparted || _isShuttingDown) return;
        _isAnimating = true;
        _bubbleService.Close();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double totalWidth = width + (AuraPadding * 2.0);
        double totalHeight = height + (AuraPadding * 2.0);
        Point startCenter = new(Left + AuraPadding + (width / 2.0), Top + AuraPadding + (height / 2.0));

        SplitAura(spreadMultiplier: 2.5, opacity: 0.75);
        _soundService.Play(SoundEffect.GlitchBurst);

        var vanishDuration = TimeSpan.FromMilliseconds(120);
        var vanishOp = new DoubleAnimation(1.0, 0.0, vanishDuration);
        var vanishScaleX = new DoubleAnimation(1.0, 0.25, vanishDuration);
        var vanishScaleY = new DoubleAnimation(1.0, 1.35, vanishDuration);

        vanishOp.Completed += (_, _) =>
        {
            if (_isShuttingDown || _isDeparted)
            {
                _isAnimating = false;
                return;
            }

            var work = GetSelectedMonitor().WorkAreaDip;
            Point targetPos = DragThrowPhysics.PickSafeRespawnPosition(work, totalWidth, totalHeight, startCenter, _rand);
            Point targetCenter = new(targetPos.X + AuraPadding + (width / 2.0), targetPos.Y + AuraPadding + (height / 2.0));

            Left = targetPos.X;
            Top = targetPos.Y;
            ChangeToRandomSprite();
            ResetCharacterTransforms();
            SplitAura(spreadMultiplier: 2.4, opacity: 0.7);

            _soundService.Play(SoundEffect.ArriveLightning);
            _screenGlitchService.TriggerBurst(ScreenGlitchLevel.Medium, 160);
            LightningOverlayWindow.StrikeCinematic(
                startCenter,
                targetCenter,
                showLockOnReticle: false,
                preStrikeMs: 0,
                strikeMs: 260,
                shockwaveRadius: 95 * scale,
                shockwaveOrigin: targetCenter,
                targetBounds: work);

            var appearDuration = TimeSpan.FromMilliseconds(160);
            var appearOp = new DoubleAnimation(0.0, 1.0, appearDuration);
            var appearScaleX = new DoubleAnimation(1.25, 1.0, appearDuration) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            var appearScaleY = new DoubleAnimation(0.75, 1.0, appearDuration) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 } };
            appearOp.Completed += (_, _) =>
            {
                ResetCharacterTransforms();
                JitterAura();
                _isAnimating = false;
                ResetIdleTimer();
                UpdateBubblePosition();
            };

            BeginAnimation(OpacityProperty, appearOp);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, appearScaleX);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, appearScaleY);
        };

        BeginAnimation(OpacityProperty, vanishOp);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, vanishScaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, vanishScaleY);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        ResetIdleTimer();
    }

    private void InitializeSprites()
    {
        for (int i = 0; i < CharacterSpriteUris.Length; i++)
        {
            var uri = new Uri($"pack://application:,,,/ProjectCapricorn;component/{CharacterSpriteUris[i]}", UriKind.Absolute);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            _characterBitmaps[i] = bmp;
        }
        _currentSpriteIndex = 0;
        CharacterImage.Source = _characterBitmaps[0];
        UpdateAuraBrushesSource();
    }

    public void ChangeToRandomSprite()
    {
        if (_characterBitmaps.Length <= 1) return;
        int nextIndex;
        do
        {
            nextIndex = _rand.Next(_characterBitmaps.Length);
        } while (nextIndex == _currentSpriteIndex);

        _currentSpriteIndex = nextIndex;
        CharacterImage.Source = _characterBitmaps[_currentSpriteIndex];
        UpdateAuraBrushesSource();
    }

    private void UpdateAuraBrushesSource()
    {
        var source = _characterBitmaps[_currentSpriteIndex];
        AuraBrush1.ImageSource = source;
        AuraBrush2.ImageSource = source;
        AuraBrush3.ImageSource = source;
    }

    public void JitterAura()
    {
        if (_isDeparted) return;

        double scale = CharacterImage.Width > 0 ? (CharacterImage.Width / BaseSize) : 1.0;

        // Слой 1: компактный сдвиг влево (от -12 до -5 px)
        AuraTransform1.X = _rand.Next(-12, -4) * scale;
        AuraTransform1.Y = _rand.Next(-6, 7) * scale;
        AuraLayer1.Opacity = 0.35 + (_rand.NextDouble() * 0.20);
        AuraLayer1.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];

        // Слой 2: компактный сдвиг вправо (от 5 до 12 px)
        AuraTransform2.X = _rand.Next(5, 13) * scale;
        AuraTransform2.Y = _rand.Next(-6, 7) * scale;
        AuraLayer2.Opacity = 0.35 + (_rand.NextDouble() * 0.20);
        AuraLayer2.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];

        // Слой 3: компактный вертикальный/диагональный сдвиг (от ±5 до ±12 px)
        AuraTransform3.X = _rand.Next(-8, 9) * scale;
        AuraTransform3.Y = (_rand.Next(0, 2) == 0 ? _rand.Next(-12, -4) : _rand.Next(5, 13)) * scale;
        AuraLayer3.Opacity = 0.30 + (_rand.NextDouble() * 0.20);
        AuraLayer3.Fill = AuraColorBrushes[_rand.Next(AuraColorBrushes.Length)];
    }

    private void GlitchTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || Visibility != Visibility.Visible || Opacity <= 0.05)
        {
            if (GlitchCanvas.Children.Count > 0) GlitchCanvas.Children.Clear();
            return;
        }

        _glitchTicks++;
        if (_glitchTicks % 3 == 0)
        {
            JitterAura();
        }

        RenderGlitchArtifacts(isBurst: _isAnimating);
    }

    private void RenderGlitchArtifacts(bool isBurst)
    {
        GlitchCanvas.Children.Clear();

        double w = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double h = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;

        int count = isBurst ? _rand.Next(8, 16) : _rand.Next(2, 6);

        for (int i = 0; i < count; i++)
        {
            double barWidth = _rand.Next((int)(w * 0.15), (int)(w * 0.90));
            double barHeight = _rand.Next(2, isBurst ? 10 : 7);
            double left = _rand.Next(0, Math.Max(1, (int)(w - barWidth)));
            double top = _rand.Next(0, Math.Max(1, (int)(h - barHeight)));

            var rect = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                Fill = PaletteBrushes[_rand.Next(PaletteBrushes.Length)],
                Opacity = 0.45 + (_rand.NextDouble() * 0.45)
            };

            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
            GlitchCanvas.Children.Add(rect);
        }
    }
}
