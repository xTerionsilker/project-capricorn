using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace ProjectCapricorn;

public partial class MainWindow : Window, ICharacterView, IDisposable
{
    private const double BaseSize = 256.0;
    private const double AuraPadding = 40.0;
    private const int DepartAnticipationMs = 180;
    private const int DepartSlipMs = 240;
    private const int ArriveSeamMs = 160;
    private const int ArriveMaterializeMs = 200;
    private const int ArriveSettleMs = 120;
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
    private readonly DispatcherTimer _perchTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private IntPtr _perchHwnd;
    private uint _perchPid;
    private CapriPerchPose? _perchPose;
    private double _perchPlacementFraction;
    private double _perchScaleX = 1.0;
    private double _perchScaleY = 1.0;
    private ForegroundWindowPhysicalRect _perchMonitorRect;
    private WindowPhysicalRect _perchLastRect;
    private readonly DispatcherTimer _returnPerchTimer = new() { Interval = TimeSpan.FromMilliseconds(4000) };
    private IntPtr _returnHwnd;
    private uint _returnPid;
    private CapriPerchPose? _returnPose;
    private double _returnPlacementFraction;
    private double _returnScaleX = 1.0;
    private double _returnScaleY = 1.0;
    private ForegroundWindowPhysicalRect _returnMonitorRect;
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
    private bool _idleMotionActive;
    private Point _dragAnchor;
    private readonly DragThrowPhysics _dragPhysics = new();
    private bool _isGliding;
    private double _glideVx;
    private double _glideVy;
    private long _lastGlideTicks;
    private readonly List<Rectangle> _glitchRectPool = new(16);
    private readonly Random _rand = new();
    private readonly List<BitmapImage> _characterBitmaps = [];
    private int _currentSpriteIndex;
    private bool _disposed;

    public bool IsDeparted => _isDeparted;
    public bool IsAnimating => _isAnimating;

    public static SolidColorBrush[] PaletteBrushes => CapriPalette.AllColors;
    public static SolidColorBrush[] AuraColorBrushes => CapriPalette.AccentColors;

    public static readonly string[] CharacterSpriteUris =
    [
        "Assets/Sprites/Character/1.png",
        "Assets/Sprites/Character/2.png",
        "Assets/Sprites/Character/3.png",
        "Assets/Sprites/Character/4.png",
        "Assets/Sprites/Character/5.png",
        "Assets/Sprites/Character/6.png"
    ];

    public void AllowImmediateClose() => _allowImmediateClose = true;
    public void SyncTrailOverlayBounds(ScreenBounds? bounds) => _trailOverlay?.SyncBounds(bounds?.ToWpfRect());
    public void ResetIdleTimer() => _idleSecondsPassed = 0;

    public MainWindow(Func<ICharacterView, IHudCoordinator> coordinatorFactory, bool launchedViaUsb = false)
    {
        ArgumentNullException.ThrowIfNull(coordinatorFactory);
        InitializeComponent();
        InitializeSprites();
        _launchedViaUsb = launchedViaUsb;
        _coordinator = coordinatorFactory(this);

        ApplyScale(_coordinator.Settings.ScalePercent);
        _perchTimer.Tick += PerchTimer_Tick;
        _returnPerchTimer.Tick += ReturnPerchTimer_Tick;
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
        WindowClickThroughHelper.HideFromTaskSwitcher(this, preventActivation: false);
        if (!_launchedViaUsb) return;
        _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
        _hwndSource?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmDeviceChange)
        {
            long eventCode = wParam.ToInt64();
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
        _trailOverlay.SyncBounds(_coordinator.GetGlitchTargetBounds()?.ToWpfRect());

        _coordinator.Initialize();
        if (_coordinator.Settings.FirstRunCompleted)
        {
            PlayMaterializeAnimation(forShutdown: false);
        }
        else
        {
            // Первый запуск: сцена «взлома» вместо обычной материализации;
            // по завершении оверлей вызовет PlayStartupMaterialize(isFirstRun: true).
            // Idle-таймер на время сцены обнуляем, чтобы Капри не «ушла» молнией посреди взлома.
            ResetIdleTimer();
            _coordinator.ShowFirstRunIntrusion();
        }
    }

    private void IdleTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || _isAnimating || _coordinator.HasPendingSelection) return;
        int timeoutSeconds = _coordinator.Settings.IdleTimeoutSeconds;
        if (timeoutSeconds <= 0) return; // Бесконечный период: по бездействию не уходит.
        _idleSecondsPassed++;
        if (_idleSecondsPassed >= timeoutSeconds) DepartWithLightning();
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
        DetachPerch();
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
            double minY = work.Top + 40;
            Left = minX + (_rand.NextDouble() * Math.Max(0, work.Right - totalWidth - 40 - minX));
            Top = minY + (_rand.NextDouble() * Math.Max(0, work.Bottom - totalHeight - 40 - minY));
            ChangeToRandomSprite();
            Opacity = 0;
            Visibility = Visibility.Visible;
            PlayMaterializeAnimation(forShutdown: true);
            return;
        }

        Opacity = 1.0;
        PlayShutdownCollapseAnimation();
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        StopGlide();
        _trailOverlay?.Close();
        _idleTimer.Stop();
        _glitchTimer.Stop();
        _perchTimer.Stop();
        _returnPerchTimer.Stop();
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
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

        // Амплитуды дрейфа покачивания заданы в масштабе спрайта на момент старта —
        // при живом idle пересобираем их под новый размер (старт цикла из нуля).
        if (_idleMotionActive) StartSwayAnimations();

        // Новый размер спрайта: трекер посадки пересчитает точку на гребне в следующий тик.
        if (_perchHwnd != IntPtr.Zero) _perchLastRect = default;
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
        DetachPerch();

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

    private void InitializeSprites()
    {
        _characterBitmaps.Clear();

        foreach (string relativeUri in CharacterSpriteUris)
        {
            BitmapImage? bmp = TryLoadBitmap(
                new Uri($"pack://application:,,,/ProjectCapricorn;component/{relativeUri}", UriKind.Absolute));
            if (bmp != null) _characterBitmaps.Add(bmp);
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

        // В покое смена спрайта — короткий глитч-провал прозрачности с заменой на дне:
        // поза «пересобирается», а не щёлкает. В сценах прилёта/ухода и подавлении — мгновенно.
        bool animateFlicker = !_isAnimating && IsVisible
            && !_isLowResourceMode && !_isEffectsSuppressed
            && !WindowAnimationHelper.AreEffectsSuppressed;
        if (!animateFlicker)
        {
            SetCurrentSprite(_currentSpriteIndex);
            return;
        }

        var dip = new DoubleAnimation(0.3, TimeSpan.FromMilliseconds(70));
        dip.Completed += (_, _) =>
        {
            SetCurrentSprite(_currentSpriteIndex);
            CharacterImage.BeginAnimation(OpacityProperty,
                new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(120)));
        };
        CharacterImage.BeginAnimation(OpacityProperty, dip);
    }

    private bool SetCurrentSprite(int index)
    {
        if ((uint)index >= (uint)_characterBitmaps.Count) return false;
        _currentSpriteIndex = index;
        CharacterImage.Source = _characterBitmaps[index];
        UpdateAuraBrushesSource();
        return true;
    }

    private void UpdateAuraBrushesSource()
    {
        var source = _characterBitmaps[_currentSpriteIndex];
        AuraBrush1.ImageSource = source;
        AuraBrush2.ImageSource = source;
        AuraBrush3.ImageSource = source;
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

    public void SetFocusModeIndicator(bool active)
    {
        FocusIndicator.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
    }
}
