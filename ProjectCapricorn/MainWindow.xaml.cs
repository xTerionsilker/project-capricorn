using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace ProjectCapricorn;

public partial class MainWindow : Window, ICharacterView, IDisposable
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
    private const int WmDeviceChange = 0x0219;
    private const int DbtDevNodesChanged = 0x0007;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private readonly bool _launchedViaUsb;
    private HwndSource? _hwndSource;
    private readonly IHudCoordinator _coordinator;
    private GlitchTrailOverlayWindow? _trailOverlay;
    private readonly DispatcherTimer _idleTimer = new();
    private readonly DispatcherTimer _glitchTimer = new();
    private string? _pendingArrivalMessage;
    private string? _pendingArrivalHeader;
    private string? _pendingArrivalStatus;
    private int _pendingArrivalSeconds = 3;
    private bool _suppressDefaultArrivalMessage;
    private int _idleSecondsPassed;
    private int _glitchTicks;
    private bool _isDeparted;
    private bool _isAnimating;
    private bool _isLowResourceMode;
    private bool _isEffectsSuppressed;
    private bool _isShuttingDown;
    private bool _allowImmediateClose;
    private bool _isDragging;
    private Point _dragAnchor;
    private readonly DragThrowPhysics _dragPhysics = new();
    private bool _isGliding;
    private double _glideVx;
    private double _glideVy;
    private long _lastGlideTicks;
    private readonly List<Rectangle> _glitchRectPool = new(16);
    private readonly Random _rand = new();

    public bool IsDeparted => _isDeparted;
    public bool IsAnimating => _isAnimating;
    public void AttachHostServices(TrayIconService trayService, GlobalHotkeyService hotkeyService)
    {
        trayService.Initialize(this);
        hotkeyService.Attach(this);
    }

    public void AllowImmediateClose() => _allowImmediateClose = true;
    public void SyncTrailOverlayBounds(Rect? bounds) => _trailOverlay?.SyncBounds(bounds);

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

    private readonly List<BitmapImage> _characterBitmaps = [];
    private int _currentSpriteIndex;

    static MainWindow()
    {
        foreach (var b in PaletteBrushes) b.Freeze();
        foreach (var b in AuraColorBrushes) b.Freeze();
    }

    public MainWindow(
        Func<ICharacterView, IHudCoordinator> coordinatorFactory,
        bool launchedViaUsb = false)
    {
        ArgumentNullException.ThrowIfNull(coordinatorFactory);
        InitializeComponent();
        InitializeSprites();
        _launchedViaUsb = launchedViaUsb;
        _coordinator = coordinatorFactory(this);

        ApplyScale(_coordinator.Settings.ScalePercent);
        Opacity = 0;

        Loaded += MainWindow_Loaded;
        LocationChanged += (_, _) => UpdateBubblePosition();
        SizeChanged += (_, _) => UpdateBubblePosition();
        Closing += MainWindow_Closing;
        Closed += MainWindow_Closed;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        if (!_launchedViaUsb) return;

        _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
        _hwndSource?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmDeviceChange)
        {
            int eventCode = wParam.ToInt32();
            if (eventCode == DbtDeviceRemoveComplete || eventCode == DbtDevNodesChanged)
            {
                _ = _coordinator.CheckUsbDrivePresenceAsync();
            }
        }
        return IntPtr.Zero;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _coordinator.Bubble.PositionProvider = () =>
        {
            double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
            return (Left + AuraPadding, Top + AuraPadding, width, height);
        };
        UpdateBubblePosition();
        _coordinator.SetCharacterOnScreen(true);

        _idleTimer.Interval = TimeSpan.FromSeconds(1);
        _idleTimer.Tick += IdleTimer_Tick;
        _idleTimer.Start();

        _glitchTimer.Interval = TimeSpan.FromMilliseconds(90);
        _glitchTimer.Tick += GlitchTimer_Tick;
        SyncGlitchTimerState();

        _trailOverlay = new GlitchTrailOverlayWindow();
        _trailOverlay.SyncBounds(_coordinator.GetGlitchTargetBounds());

        _coordinator.Initialize();
        PlayMaterializeAnimation(forShutdown: false);
    }
    private void IdleTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || _isAnimating || _coordinator.HasPendingSelection) return;

        _idleSecondsPassed++;
        if (_idleSecondsPassed >= _coordinator.Settings.IdleTimeoutSeconds)
        {
            DepartWithLightning();
        }
    }

    public void ResetIdleTimer()
    {
        _idleSecondsPassed = 0;
    }

    public void DepartWithLightning()
    {
        if (_isDeparted || _isAnimating) return;
        StopGlide();
        _isAnimating = true;
        _coordinator.Bubble.Close();

        ChangeToRandomSprite();
        SplitAura(spreadMultiplier: 2.8, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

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

        glitchOp.Completed += (_, _) =>
        {
            if (!_isShuttingDown) LaunchDepartureBolt();
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, preScaleX);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void LaunchDepartureBolt()
    {
        if (_isShuttingDown) return;
        _coordinator.SetCharacterOnScreen(false);
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double cx = Left + AuraPadding + (width / 2.0);
        double cy = Top + AuraPadding + (height / 2.0);

        var monitor = _coordinator.GetSelectedMonitor();
        Point edgePoint = FindNearestEdge(cx, cy, monitor.WorkAreaDip);
        double edgeLeft = edgePoint.X - AuraPadding - (width / 2.0);
        double edgeTop = edgePoint.Y - AuraPadding - (height / 2.0);

        _coordinator.Sound.Play(SoundEffect.DepartLightning);
        _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Strong, 240);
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
            if (_isShuttingDown) return;
            _isDeparted = true;
            _isAnimating = false;
            Visibility = Visibility.Hidden;
            _coordinator.SetCharacterOnScreen(false);
            SyncGlitchTimerState();
            _coordinator.ResetWakeWord();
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
        int displaySeconds = 3,
        bool suppressDefaultArrivalMessage = false)
    {
        if (!_isDeparted && !_isAnimating)
        {
            ResetIdleTimer();
            if (!string.IsNullOrEmpty(arrivalMessage))
            {
                _coordinator.Bubble.Show(arrivalMessage, header ?? "[CAPRI//ONLINE]", status ?? "READY", displaySeconds, SpeechBubblePriority.Normal);
            }
            return;
        }
        if (_isAnimating) return;
        _isAnimating = true;
        _pendingArrivalMessage = arrivalMessage;
        _pendingArrivalHeader = header;
        _pendingArrivalStatus = status;
        _pendingArrivalSeconds = displaySeconds;
        _suppressDefaultArrivalMessage = suppressDefaultArrivalMessage;
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double totalWidth = width + (AuraPadding * 2.0);
        double totalHeight = height + (AuraPadding * 2.0);

        var monitor = _coordinator.GetSelectedMonitor();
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
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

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
                if (_isShuttingDown) return;
                _coordinator.Sound.Play(SoundEffect.ArriveLightning);
                _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Horrible, 220);

                var flyEase = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 };
                var leftAnim = new DoubleAnimation(startLeft, targetLeft, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var topAnim = new DoubleAnimation(startTop, targetTop, TimeSpan.FromMilliseconds(ArriveFlyMs)) { EasingFunction = flyEase };
                var opAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ArriveFlyMs));

                opAnim.Completed += (_, _) =>
                {
                    if (_isShuttingDown) return;
                    StabilizeArrival(targetLeft, targetTop);
                };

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
            if (_isShuttingDown) return;
            ResetCharacterTransforms();
            _isDeparted = false;
            _isAnimating = false;
            SyncGlitchTimerState();
            _coordinator.SetCharacterOnScreen(true);
            UpdateBubblePosition();
            string? customMessage = _pendingArrivalMessage;
            string? customHeader = _pendingArrivalHeader;
            string? customStatus = _pendingArrivalStatus;
            int customSeconds = _pendingArrivalSeconds;
            bool suppressDefault = _suppressDefaultArrivalMessage;
            _pendingArrivalMessage = null;
            _pendingArrivalHeader = null;
            _pendingArrivalStatus = null;
            _suppressDefaultArrivalMessage = false;

            if (!string.IsNullOrEmpty(customMessage))
            {
                _coordinator.Bubble.Show(
                    customMessage,
                    customHeader ?? "[CAPRI//ONLINE]",
                    customStatus ?? "READY",
                    customSeconds,
                    SpeechBubblePriority.Normal);
            }
            else if (!suppressDefault)
            {
                _coordinator.Bubble.Show(
                    CapriPhrases.ArriveOnline,
                    "[CAPRI//ONLINE]",
                    "READY",
                    3,
                    SpeechBubblePriority.Ambient);
            }
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, glitchScaleX);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, glitchScaleY);
        BeginAnimation(OpacityProperty, glitchOp);
    }

    private void PlayMaterializeAnimation(bool forShutdown)
    {
        _isAnimating = true;
        SplitAura(spreadMultiplier: 2.4, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.StartupBoot);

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
            if (forShutdown)
            {
                ResetCharacterTransforms();
                _isDeparted = false;
                PlayShutdownCollapseAnimation();
                return;
            }
            if (_isShuttingDown) return;
            ResetCharacterTransforms();
            JitterAura();
            _isAnimating = false;
            ResetIdleTimer();
            _coordinator.Bubble.Show(CapriPhrases.BootOnline, "[CAPRI//BOOT]", "ONLINE", 3);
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
    public void ToggleOrBringCapri()
    {
        if (_isDeparted) ArriveWithLightning();
        else DepartWithLightning();
    }



    private void UpdateBubblePosition()
    {
        if (_isDeparted) return;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        _coordinator.Bubble.UpdatePosition(Left + AuraPadding, Top + AuraPadding, width, height);
        _coordinator.UpdateTranscriptPosition(Left + AuraPadding, Top + AuraPadding, width, height);
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowImmediateClose) return;
        e.Cancel = true;
        ShutdownWithAnimation();
    }

    public void ShutdownWithAnimation()
    {
        if (_isShuttingDown) return;
        StopGlide();
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
        }
        _isShuttingDown = true;
        _isAnimating = true;

        _idleTimer.Stop();
        _glitchTimer.Stop();
        _trailOverlay?.Close();
        _coordinator.PrepareForShutdown();

        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);
        BeginAnimation(OpacityProperty, null);
        ResetCharacterTransforms();

        if (!IsLoaded)
        {
            _allowImmediateClose = true;
            Application.Current.Shutdown();
            return;
        }

        if (_isDeparted || Visibility != Visibility.Visible)
        {
            var work = _coordinator.GetSelectedMonitor().WorkAreaDip;
            double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
            double totalWidth = width + (AuraPadding * 2.0);
            double totalHeight = height + (AuraPadding * 2.0);
            double minX = work.Left + 40;
            double maxX = Math.Max(minX, work.Right - totalWidth - 40);
            double minY = work.Top + 40;
            double maxY = Math.Max(minY, work.Bottom - totalHeight - 40);

            Left = minX + (_rand.NextDouble() * (maxX - minX));
            Top = minY + (_rand.NextDouble() * (maxY - minY));
            ChangeToRandomSprite();
            Opacity = 0;
            Visibility = Visibility.Visible;
            PlayMaterializeAnimation(forShutdown: true);
            return;
        }

        Opacity = 1.0;
        PlayShutdownCollapseAnimation();
    }

    private void PlayShutdownCollapseAnimation()
    {
        SplitAura(spreadMultiplier: 3.0, opacity: 0.85);
        _coordinator.Sound.Play(SoundEffect.ShutdownPowerOff);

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
        _trailOverlay?.Close();
        _idleTimer.Stop();
        _glitchTimer.Stop();
        Dispose();
    }

    private bool _disposed;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _coordinator.Dispose();
        GC.SuppressFinalize(this);
    }

    public void ApplyScale(double scalePercent)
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

    public void MoveToMonitorCenter(DisplayMonitorInfo monitor)
    {
        if (_isDeparted || _isAnimating) return;

        var work = monitor.WorkAreaDip;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double totalW = width + (AuraPadding * 2.0);
        double totalH = height + (AuraPadding * 2.0);
        Left = work.Left + Math.Max(40, (work.Width - totalW) / 2.0);
        Top = work.Top + Math.Max(40, (work.Height - totalH) / 2.0);
        UpdateBubblePosition();
        _coordinator.SetCharacterOnScreen(true);
    }









    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopGlide();
        ResetIdleTimer();
        _coordinator.ScheduleNextSelfReminder();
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
        _coordinator.OpenSettingsWindow();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        ResetIdleTimer();
        const double step = 24.0;
        switch (e.Key)
        {
            case Key.Left:
                Left -= step;
                e.Handled = true;
                break;
            case Key.Right:
                Left += step;
                e.Handled = true;
                break;
            case Key.Up:
                Top -= step;
                e.Handled = true;
                break;
            case Key.Down:
                Top += step;
                e.Handled = true;
                break;
            case Key.Enter:
            case Key.Space:
            case Key.Apps:
                _coordinator.OpenSettingsWindow();
                e.Handled = true;
                break;
            case Key.Escape:
                DepartWithLightning();
                e.Handled = true;
                break;
        }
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
        var work = _coordinator.GetSelectedMonitor().WorkAreaDip;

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
        _coordinator.Bubble.Close();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;
        double scale = width / BaseSize;
        double totalWidth = width + (AuraPadding * 2.0);
        double totalHeight = height + (AuraPadding * 2.0);
        Point startCenter = new(Left + AuraPadding + (width / 2.0), Top + AuraPadding + (height / 2.0));

        SplitAura(spreadMultiplier: 2.5, opacity: 0.75);
        _coordinator.Sound.Play(SoundEffect.GlitchBurst);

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

            var work = _coordinator.GetSelectedMonitor().WorkAreaDip;
            Point targetPos = DragThrowPhysics.PickSafeRespawnPosition(work, totalWidth, totalHeight, startCenter, _rand);
            Point targetCenter = new(targetPos.X + AuraPadding + (width / 2.0), targetPos.Y + AuraPadding + (height / 2.0));

            Left = targetPos.X;
            Top = targetPos.Y;
            ChangeToRandomSprite();
            ResetCharacterTransforms();
            SplitAura(spreadMultiplier: 2.4, opacity: 0.7);

            _coordinator.Sound.Play(SoundEffect.ArriveLightning);
            _coordinator.ScreenGlitch.TriggerBurst(ScreenGlitchLevel.Medium, 160);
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
        ModAssetService.EnsureModDirectoriesExist();
        _characterBitmaps.Clear();

        var resolved = ModAssetService.ResolveCharacterSprites(CharacterSpriteUris);
        foreach (SpriteAssetSource source in resolved)
        {
            BitmapImage? bmp = null;
            if (source.IsModFile && source.FilePath != null)
            {
                bmp = TryLoadBitmap(new Uri(source.FilePath, UriKind.Absolute));
            }

            if (bmp == null && source.BuiltInRelativeUri != null)
            {
                bmp = TryLoadBitmap(new Uri($"pack://application:,,,/ProjectCapricorn;component/{source.BuiltInRelativeUri}", UriKind.Absolute));
            }

            if (bmp != null)
            {
                _characterBitmaps.Add(bmp);
            }
        }

        if (_characterBitmaps.Count == 0) return;

        _currentSpriteIndex = 0;
        CharacterImage.Source = _characterBitmaps[0];
        UpdateAuraBrushesSource();
    }

    private static BitmapImage? TryLoadBitmap(Uri uri)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public void ChangeToRandomSprite()
    {
        if (_characterBitmaps.Count <= 1) return;
        int nextIndex;
        do
        {
            nextIndex = _rand.Next(_characterBitmaps.Count);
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

    public void SetLowResourceMode(bool enabled)
    {
        if (_isLowResourceMode == enabled) return;
        _isLowResourceMode = enabled;
        SyncGlitchTimerState();
    }

    public void SetEffectsSuppressed(bool suppressed)
    {
        if (_isEffectsSuppressed == suppressed) return;
        _isEffectsSuppressed = suppressed;
        SyncGlitchTimerState();
    }

    private void SyncGlitchTimerState()
    {
        bool shouldRun = !_isLowResourceMode && !_isEffectsSuppressed && !_isDeparted;
        if (shouldRun)
        {
            if (!_glitchTimer.IsEnabled) _glitchTimer.Start();
        }
        else
        {
            _glitchTimer.Stop();
            HideAllGlitchRects();
        }
    }

    private void HideAllGlitchRects()
    {
        foreach (var rect in _glitchRectPool)
        {
            rect.Visibility = Visibility.Collapsed;
        }
    }

    private void GlitchTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || Visibility != Visibility.Visible || Opacity <= 0.05)
        {
            HideAllGlitchRects();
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
        double w = CharacterImage.Width > 0 ? CharacterImage.Width : BaseSize;
        double h = CharacterImage.Height > 0 ? CharacterImage.Height : BaseSize;

        int count = isBurst ? _rand.Next(8, 16) : _rand.Next(2, 6);

        for (int i = 0; i < count; i++)
        {
            Rectangle rect;
            if (i < _glitchRectPool.Count)
            {
                rect = _glitchRectPool[i];
                rect.Visibility = Visibility.Visible;
            }
            else
            {
                rect = new Rectangle();
                _glitchRectPool.Add(rect);
                GlitchCanvas.Children.Add(rect);
            }

            double barWidth = _rand.Next((int)(w * 0.15), (int)(w * 0.90));
            double barHeight = _rand.Next(2, isBurst ? 10 : 7);
            double left = _rand.Next(0, Math.Max(1, (int)(w - barWidth)));
            double top = _rand.Next(0, Math.Max(1, (int)(h - barHeight)));

            rect.Width = barWidth;
            rect.Height = barHeight;
            rect.Fill = PaletteBrushes[_rand.Next(PaletteBrushes.Length)];
            rect.Opacity = 0.45 + (_rand.NextDouble() * 0.45);
            Canvas.SetLeft(rect, left);
            Canvas.SetTop(rect, top);
        }

        for (int i = count; i < _glitchRectPool.Count; i++)
        {
            _glitchRectPool[i].Visibility = Visibility.Collapsed;
        }
    }
}
