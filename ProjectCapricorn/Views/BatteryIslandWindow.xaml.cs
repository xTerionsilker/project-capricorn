using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public sealed record BatteryDeviceRow(
    string ShortTag,
    string BracketTag,
    string Name,
    string PercentText,
    double BarWidth,
    Brush StatusBrush);

public partial class BatteryIslandWindow : Window, IIslandLayoutParticipant
{
    private const double ChamferSize = 9.0;
    private const double RackWidth = 312.0;
    private const double CompactHeight = 48.0;
    private const double BatteryBarMaxWidth = 60.0;

    private readonly IslandHoverController _hoverController;
    private string? _lastMonitorDeviceName;
    private int _deviceCount;
    private bool _isExpanded;
    private bool _isModeAnimating;
    private bool _isLowAlertActive;
    private bool _lastLowState;
    private bool _isHiding;

    public string LayoutKey => "battery";

    public string? MonitorDeviceName
    {
        get => _lastMonitorDeviceName;
        set => _lastMonitorDeviceName = value;
    }

    public bool IsIslandVisible => IsVisible && !_isHiding;
    public double IslandWidth => ActualWidth > 0 ? ActualWidth : Width;
    public double IslandHeight => ActualHeight > 0 ? ActualHeight : Height;

    public double IslandLeft
    {
        set { BeginAnimation(LeftProperty, null); Left = value; }
    }

    public double IslandTop
    {
        set { BeginAnimation(TopProperty, null); Top = value; }
    }

    public event EventHandler? LayoutChanged;

    public BatteryIslandWindow()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => LayoutChanged?.Invoke(this, EventArgs.Empty);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, IslandContentClip, maxShiftX: 2.0);
        _hoverController = new IslandHoverController(() => SetExpandedMode(true), () => SetExpandedMode(false));
        _hoverController.AttachHoverTracking(this, IslandContentClip);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
        WindowClickThroughHelper.EnableClickThrough(this);
    }

    private string? _lastDevicesSignature;

    public void UpdateDevices(IReadOnlyList<DeviceBatteryInfo> devices, string? monitorDeviceName)
    {
        string signature = BuildDevicesSignature(devices);
        if (IsVisible && !_isHiding && signature == _lastDevicesSignature && monitorDeviceName == _lastMonitorDeviceName)
        {
            return;
        }

        _lastDevicesSignature = signature;
        _lastMonitorDeviceName = monitorDeviceName;
        _deviceCount = devices.Count;

        var rows = devices.Select(d =>
        {
            Brush statusBrush = d.IsLow ? CapriPalette.HazardRed : (d.Percent >= 50 ? CapriPalette.NeonGreen : CapriPalette.ElectricBlue);
            return new BatteryDeviceRow(
                d.ShortTag,
                $"[{d.ShortTag}]",
                d.Name,
                d.IsLow ? $"{d.Percent}%!" : $"{d.Percent}%",
                BatteryBarMaxWidth * Math.Clamp(d.Percent / 100.0, 0.0, 1.0),
                statusBrush);
        }).ToList();

        CompactDevicesItems.ItemsSource = rows.Take(3).ToList();
        ExpandedDevicesItems.ItemsSource = rows;

        bool hasDevices = rows.Count > 0;
        CompactEmptyText.Visibility = hasDevices ? Visibility.Collapsed : Visibility.Visible;
        CompactDevicesItems.Visibility = hasDevices ? Visibility.Visible : Visibility.Collapsed;
        ExpandedEmptyText.Visibility = hasDevices ? Visibility.Collapsed : Visibility.Visible;
        ExpandedDevicesItems.Visibility = hasDevices ? Visibility.Visible : Visibility.Collapsed;

        if (hasDevices && IsVisible && !WindowAnimationHelper.AreEffectsSuppressed)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, AnimateBatteryBars);
        }

        bool anyLow = devices.Any(d => d.IsLow);
        if (anyLow != _lastLowState)
        {
            _lastLowState = anyLow;
            WindowAnimationHelper.TriggerGlitch(this);
        }
        UpdateAlertVisuals(anyLow);

        if (_isExpanded && !_isModeAnimating)
        {
            BeginAnimation(HeightProperty, null);
            Height = ComputeExpandedHeight();
        }

        LayoutChanged?.Invoke(this, EventArgs.Empty);

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
            WindowAnimationHelper.PlayIslandBoot(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale);
        }
    }

    // Сегменты развёрнутого списка не пересоздаются через binding-анимацию ширины:
    // бар уже имеет финальную ширину, а ScaleX даёт лёгкую «осадку» при обновлении.
    private void AnimateBatteryBars()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        foreach (var node in Descendants(ExpandedDevicesItems))
        {
            if (node is not Border { OpacityMask: not null } bar) continue;
            if (bar.RenderTransform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(0.85, 1.0, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
            }
            bar.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0.6, 1.0, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private static string BuildDevicesSignature(IReadOnlyList<DeviceBatteryInfo> devices)
    {
        if (devices.Count == 0) return string.Empty;
        var sb = new System.Text.StringBuilder(devices.Count * 24);
        for (int i = 0; i < devices.Count; i++)
        {
            var d = devices[i];
            sb.Append(d.ShortTag).Append('|').Append(d.Name).Append('|').Append(d.Percent).Append('|').Append(d.IsLow ? '1' : '0').Append(';');
        }
        return sb.ToString();
    }

    private void UpdateAlertVisuals(bool anyLow)
    {
        if (anyLow)
        {
            IslandFrame.Stroke = CapriPalette.HazardRed;
            TopLeftBracket.Stroke = CapriPalette.HazardRed;
            BottomRightBracket.Stroke = CapriPalette.HazardRed;
            SpineBar.Fill = CapriPalette.HazardRed;
            CompactAlertBadge.Visibility = Visibility.Visible;
            ExpandedStatusBadge.Text = "[! LOW_BATT]";
            ExpandedStatusBadge.Foreground = CapriPalette.HazardRed;

            if (!_isLowAlertActive && SystemParameters.ClientAreaAnimation)
            {
                _isLowAlertActive = true;
                var pulse = new DoubleAnimation(1.0, 0.25, TimeSpan.FromMilliseconds(650))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever
                };
                CompactAlertBadge.BeginAnimation(OpacityProperty, pulse);
                ExpandedStatusBadge.BeginAnimation(OpacityProperty, pulse);
            }
        }
        else
        {
            IslandFrame.Stroke = CapriPalette.ElectricBlue;
            TopLeftBracket.Stroke = CapriPalette.NeonGreen;
            BottomRightBracket.Stroke = CapriPalette.NeonGreen;
            SpineBar.Fill = CapriPalette.ElectricBlue;
            CompactAlertBadge.Visibility = Visibility.Collapsed;
            ExpandedStatusBadge.Text = "[OK]";
            ExpandedStatusBadge.Foreground = CapriPalette.NeonGreen;

            if (_isLowAlertActive)
            {
                _isLowAlertActive = false;
                CompactAlertBadge.BeginAnimation(OpacityProperty, null);
                ExpandedStatusBadge.BeginAnimation(OpacityProperty, null);
            }
        }
    }

    public void HideIsland()
    {
        if (!IsVisible || _isHiding) return;
        _hoverController.CancelPendingCollapse();
        if (_isLowAlertActive)
        {
            _isLowAlertActive = false;
            CompactAlertBadge.BeginAnimation(OpacityProperty, null);
            ExpandedStatusBadge.BeginAnimation(OpacityProperty, null);
        }
        _isHiding = true;
        WindowAnimationHelper.PlayIslandShutdown(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale, () =>
        {
            if (_isHiding)
            {
                _isHiding = false;
                SetExpandedMode(false);
                Hide();
            }
        });
    }

    private double ComputeExpandedHeight() => Math.Clamp(56.0 + (Math.Max(1, _deviceCount) * 22.0), 78.0, 176.0);

    private void SetExpandedMode(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;

        double targetHeight = expanded ? ComputeExpandedHeight() : CompactHeight;
        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

        FrameworkElement activePanel = expanded ? ExpandedPanel : CompactPanel;
        if (!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(HeightProperty, null);
            activePanel.BeginAnimation(OpacityProperty, null);
            Height = targetHeight;
            activePanel.Opacity = 1.0;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var hAnim = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };

        _isModeAnimating = true;
        hAnim.Completed += (_, _) => _isModeAnimating = false;

        BeginAnimation(HeightProperty, hAnim);
        activePanel.BeginAnimation(OpacityProperty, fadeAnim);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e) => _hoverController.HandleHoverEnter();

    private void Window_MouseLeave(object sender, MouseEventArgs e) => _hoverController.HandleHoverLeave();

    private void IslandContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width;
        double h = e.NewSize.Height;
        if (w <= 0 || h <= 0) return;

        HudGeometryHelper.ApplyIslandChrome(IslandFrame, IslandContentClip, TopLeftBracket, BottomRightBracket, w, h, ChamferSize);
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }
}
