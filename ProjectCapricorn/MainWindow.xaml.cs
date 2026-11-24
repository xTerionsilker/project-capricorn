using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace ProjectCapricorn;

public partial class MainWindow : Window
{
    private const double BaseSize = 256.0;
    private readonly SettingsService _settingsService = new();
    private readonly AppSettings _settings;
    private SettingsWindow? _activeSettingsWindow;

    private readonly SpeechBubbleService _bubbleService = new();
    private readonly SpotifyMediaService _spotifyService = new();
    private readonly WakeWordDetector _wakeWordDetector = new();
    private readonly CommandDispatcher _commandDispatcher;
    private readonly VoskSpeechRecognitionService _speechService = new();
    private readonly TrayIconService _trayService = new();

    private readonly DispatcherTimer _idleTimer = new();
    private int _idleSecondsPassed;
    private bool _isDeparted;
    private bool _isAnimating;
    private readonly Random _rand = new();

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsService.Load();
        _commandDispatcher = new CommandDispatcher(_spotifyService, _bubbleService);

        ApplyScale(_settings.ScalePercent);

        Loaded += MainWindow_Loaded;
        LocationChanged += (_, _) => UpdateBubblePosition();
        SizeChanged += (_, _) => UpdateBubblePosition();
        Closed += MainWindow_Closed;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _bubbleService.PositionProvider = () =>
        {
            double width = CharacterImage.Width > 0 ? CharacterImage.Width : ActualWidth;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : ActualHeight;
            return (Left, Top, width, height);
        };
        UpdateBubblePosition();

        _trayService.Initialize(this);
        _trayService.LeftClicked += () => Dispatcher.Invoke(ToggleOrBringCapri);
        _trayService.RightClicked += () => Dispatcher.Invoke(ShowTrayContextMenu);

        _idleTimer.Interval = TimeSpan.FromSeconds(1);
        _idleTimer.Tick += IdleTimer_Tick;
        _idleTimer.Start();

        _speechService.StatusReported += (msg, status) =>
        {
            _bubbleService.Show(msg, "[CAPRI//VOICE]", status, 3);
        };
        _speechService.SpeechRecognized += OnSpeechRecognized;

        _ = Task.Run(async () =>
        {
            try { await _speechService.InitializeAndStartAsync(); }
            catch (Exception ex) { _bubbleService.Show($"Ошибка голосового модуля: {ex.Message}", "[CAPRI//ERROR]", "FAIL", 4); }
        });
    }
    private void OnSpeechRecognized(string rawText)
    {
        if (!_wakeWordDetector.ProcessInput(rawText, out string? commandText, out bool isWakeTriggered))
        {
            // Без обращения "Капри" / "Каприкорн" микрофон игнорируется
            return;
        }

        Dispatcher.Invoke(() =>
        {
            ResetIdleTimer();
            if (_isDeparted)
            {
                ArriveWithLightning();
            }

            if (isWakeTriggered && string.IsNullOrEmpty(commandText))
            {
                _bubbleService.Show("Капри слушает...", "[CAPRI//LISTEN]", "ACTIVE", 5);
            }
            else if (!string.IsNullOrEmpty(commandText))
            {
                _commandDispatcher.Execute(commandText);
            }
        });
    }

    private void IdleTimer_Tick(object? sender, EventArgs e)
    {
        if (_isDeparted || _isAnimating) return;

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
        _isAnimating = true;

        // Кинематографичный предстартовый глитч (140 мс)
        var glitchX = new DoubleAnimationUsingKeyFrames();
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-10, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(30))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(12, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));

        var glitchOp = new DoubleAnimationUsingKeyFrames();
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(30))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
        glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));

        glitchOp.Completed += (_, _) =>
        {
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);

            double width = CharacterImage.Width > 0 ? CharacterImage.Width : ActualWidth;
            double height = CharacterImage.Height > 0 ? CharacterImage.Height : ActualHeight;
            double cx = Left + (width / 2.0);
            double cy = Top + (height / 2.0);

            Point edgePoint = FindNearestEdge(cx, cy);
            LightningOverlayWindow.Strike(new Point(cx, cy), edgePoint, durationMs: 320);

            var fadeAnim = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(200));
            var scaleXAnim = new DoubleAnimation(1.0, 0.1, TimeSpan.FromMilliseconds(200));
            var scaleYAnim = new DoubleAnimation(1.0, 0.1, TimeSpan.FromMilliseconds(200));

            fadeAnim.Completed += (_, _) =>
            {
                _isDeparted = true;
                _isAnimating = false;
                Visibility = Visibility.Hidden;
                _wakeWordDetector.Reset();
                CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                CharacterScale.ScaleX = 1.0;
                CharacterScale.ScaleY = 1.0;
                CharacterTranslate.X = 0;
                _bubbleService.Close();
            };

            CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
            BeginAnimation(OpacityProperty, fadeAnim);
        };

        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
        BeginAnimation(OpacityProperty, glitchOp);
    }
    public void ArriveWithLightning()
    {
        if (!_isDeparted && !_isAnimating) { ResetIdleTimer(); return; }
        if (_isAnimating) return;
        _isAnimating = true;
        ResetIdleTimer();

        double width = CharacterImage.Width > 0 ? CharacterImage.Width : ActualWidth;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : ActualHeight;
        if (width <= 0) width = BaseSize;
        if (height <= 0) height = BaseSize;

        var work = SystemParameters.WorkArea;
        double minX = work.Left + 40;
        double maxX = Math.Max(minX, work.Right - width - 40);
        double minY = work.Top + 40;
        double maxY = Math.Max(minY, work.Bottom - height - 40);

        double targetLeft = minX + (_rand.NextDouble() * (maxX - minX));
        double targetTop = minY + (_rand.NextDouble() * (maxY - minY));
        Point targetCenter = new(targetLeft + (width / 2.0), targetTop + (height / 2.0));

        Point startPoint = FindNearestEdge(targetCenter.X, targetCenter.Y);
        double startLeft = startPoint.X - (width / 2.0);
        double startTop = startPoint.Y - (height / 2.0);

        Left = startLeft;
        Top = startTop;
        Opacity = 0;
        Visibility = Visibility.Visible;

        CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        CharacterScale.ScaleX = 1.0;
        CharacterScale.ScaleY = 1.0;
        CharacterTranslate.X = 0;

        // Мощная разветвленная молния из края экрана
        LightningOverlayWindow.Strike(startPoint, targetCenter, durationMs: 320);

        var ease = new ExponentialEase { EasingMode = EasingMode.EaseOut };
        var leftAnim = new DoubleAnimation(startLeft, targetLeft, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
        var topAnim = new DoubleAnimation(startTop, targetTop, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
        var opAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(200));

        opAnim.Completed += (_, _) =>
        {
            Left = targetLeft;
            Top = targetTop;
            BeginAnimation(LeftProperty, null);
            BeginAnimation(TopProperty, null);

            // Кинематографичный глитч приземления и стабилизации
            var glitchX = new DoubleAnimationUsingKeyFrames();
            glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(30))));
            glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
            glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100))));
            glitchX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

            var glitchScaleX = new DoubleAnimationUsingKeyFrames();
            glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
            glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
            glitchScaleX.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

            var glitchScaleY = new DoubleAnimationUsingKeyFrames();
            glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.15, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
            glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
            glitchScaleY.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

            var glitchOp = new DoubleAnimationUsingKeyFrames();
            glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(30))));
            glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
            glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
            glitchOp.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

            glitchOp.Completed += (_, _) =>
            {
                CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, null);
                CharacterScale.ScaleX = 1.0;
                CharacterScale.ScaleY = 1.0;
                CharacterTranslate.X = 0;

                _isDeparted = false;
                _isAnimating = false;
                UpdateBubblePosition();
                _bubbleService.Show("Капри на связи!", "[CAPRI//ONLINE]", "READY", 3);
            };

            CharacterTranslate.BeginAnimation(TranslateTransform.XProperty, glitchX);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleXProperty, glitchScaleX);
            CharacterScale.BeginAnimation(ScaleTransform.ScaleYProperty, glitchScaleY);
            BeginAnimation(OpacityProperty, glitchOp);
        };

        BeginAnimation(LeftProperty, leftAnim);
        BeginAnimation(TopProperty, topAnim);
        BeginAnimation(OpacityProperty, opAnim);
    }

    private static Point FindNearestEdge(double x, double y)
    {
        var work = SystemParameters.WorkArea;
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

    private void ShowTrayContextMenu()
    {
        var menu = new ContextMenu
        {
            Background = new SolidColorBrush(Color.FromRgb(0x04, 0x00, 0x14)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x42, 0x80, 0xf1)),
            BorderThickness = new Thickness(1),
            FontFamily = new FontFamily("Consolas, 'Cascadia Code', monospace")
        };

        MenuItem CreateItem(string header, RoutedEventHandler onClick, string fgColor = "#f0f1f5")
        {
            var item = new MenuItem
            {
                Header = header,
                Background = new SolidColorBrush(Color.FromRgb(0x04, 0x00, 0x14)),
                Foreground = (Brush)new BrushConverter().ConvertFromString(fgColor)!,
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Padding = new Thickness(10, 5, 10, 5)
            };
            item.Click += onClick;
            return item;
        }

        string toggleText = _isDeparted ? "[SYNC] Призвать Капри" : "[SYNC] Отозвать Капри";
        menu.Items.Add(CreateItem(toggleText, (_, _) => ToggleOrBringCapri(), "#0fff55"));
        menu.Items.Add(CreateItem("[CONFIG] Настройки", (_, _) => OpenSettingsWindow(), "#4280f1"));
        menu.Items.Add(CreateItem("[EXIT] Выход", (_, _) => Application.Current.Shutdown(), "#fe092b"));

        menu.IsOpen = true;
    }

    private void OpenSettingsWindow()
    {
        if (_activeSettingsWindow != null && _activeSettingsWindow.IsLoaded)
        {
            _activeSettingsWindow.Activate();
            return;
        }

        _activeSettingsWindow = new SettingsWindow(_settings.ScalePercent, _settings.IdleTimeoutSeconds, OnScaleChanged, OnTimeoutChanged);
        _activeSettingsWindow.Closed += (_, _) => _activeSettingsWindow = null;
        _activeSettingsWindow.Show();
    }

    private void UpdateBubblePosition()
    {
        if (_isDeparted) return;
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : ActualWidth;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : ActualHeight;
        _bubbleService.UpdatePosition(Left, Top, width, height);
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _idleTimer.Stop();
        _trayService.Dispose();
        _speechService.Dispose();
        _bubbleService.Close();
    }
    private void ApplyScale(double scalePercent)
    {
        double newSize = BaseSize * (scalePercent / 100.0);

        if (IsLoaded && ActualWidth > 0 && ActualHeight > 0)
        {
            double centerX = Left + (ActualWidth / 2.0);
            double centerY = Top + (ActualHeight / 2.0);

            CharacterImage.Width = newSize;
            CharacterImage.Height = newSize;

            Left = centerX - (newSize / 2.0);
            Top = centerY - (newSize / 2.0);
        }
        else
        {
            CharacterImage.Width = newSize;
            CharacterImage.Height = newSize;
        }

        UpdateBubblePosition();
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

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        ResetIdleTimer();
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
            UpdateBubblePosition();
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
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        ResetIdleTimer();
    }
}
