using System.Windows;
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

public partial class BatteryIslandWindow : Window
{
    private const double ChamferSize = 9.0;
    private const double TopMarginDip = 8.0;
    private const double RightMarginDip = 12.0;
    private const double CompactWidth = 236.0;
    private const double CompactHeight = 36.0;
    private const double ExpandedWidth = 310.0;
    private const double BatteryBarMaxWidth = 48.0;

    private readonly DispatcherTimer _hoverCollapseTimer;
    private string? _lastMonitorDeviceName;
    private int _deviceCount;
    private bool _isExpanded;
    private bool _isModeAnimating;
    private bool _isLowAlertActive;
    private bool _isHiding;

    public BatteryIslandWindow()
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, IslandContentClip, maxShiftX: 2.0);
        _hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _hoverCollapseTimer.Tick += (_, _) =>
        {
            _hoverCollapseTimer.Stop();
            SetExpandedMode(false);
        };
        WindowClickThroughHelper.AttachHoverTracking(
            this,
            () =>
            {
                _hoverCollapseTimer.Stop();
                SetExpandedMode(true);
            },
            () =>
            {
                _hoverCollapseTimer.Stop();
                _hoverCollapseTimer.Start();
            });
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

        bool anyLow = devices.Any(d => d.IsLow);
        UpdateAlertVisuals(anyLow);

        if (_isExpanded && !_isModeAnimating)
        {
            BeginAnimation(HeightProperty, null);
            Height = ComputeExpandedHeight();
        }

        UpdatePosition(monitorDeviceName);

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            UpdatePosition(monitorDeviceName);
            WindowAnimationHelper.PlayGlitchOpen(this, WindowTranslate, WindowScale, sound: null);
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
        _hoverCollapseTimer.Stop();
        if (_isLowAlertActive)
        {
            _isLowAlertActive = false;
            CompactAlertBadge.BeginAnimation(OpacityProperty, null);
            ExpandedStatusBadge.BeginAnimation(OpacityProperty, null);
        }
        _isHiding = true;
        WindowAnimationHelper.PlayGlitchClose(this, WindowTranslate, WindowScale, sound: null, () =>
        {
            if (_isHiding)
            {
                _isHiding = false;
                SetExpandedMode(false);
                Hide();
            }
        });
    }

    public void UpdatePosition(string? monitorDeviceName)
    {
        _lastMonitorDeviceName = monitorDeviceName;
        if (_isModeAnimating) return;

        var work = DisplayMonitorHelper.ResolveMonitor(monitorDeviceName).WorkAreaDip;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        BeginAnimation(LeftProperty, null);
        Left = work.Right - width - RightMarginDip;
        Top = work.Top + TopMarginDip;
    }

    private double ComputeExpandedHeight() => Math.Clamp(44.0 + (Math.Max(1, _deviceCount) * 24.0), 72.0, 176.0);

    private void SetExpandedMode(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;

        double targetWidth = expanded ? ExpandedWidth : CompactWidth;
        double targetHeight = expanded ? ComputeExpandedHeight() : CompactHeight;
        var work = DisplayMonitorHelper.ResolveMonitor(_lastMonitorDeviceName).WorkAreaDip;
        double targetLeft = work.Right - targetWidth - RightMarginDip;
        Top = work.Top + TopMarginDip;

        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

        var activePanel = expanded ? ExpandedPanel : CompactPanel;
        if (!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            BeginAnimation(LeftProperty, null);
            activePanel.BeginAnimation(OpacityProperty, null);
            Width = targetWidth;
            Height = targetHeight;
            Left = targetLeft;
            activePanel.Opacity = 1.0;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var wAnim = new DoubleAnimation(targetWidth, duration) { EasingFunction = ease };
        var hAnim = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var lAnim = new DoubleAnimation(targetLeft, duration) { EasingFunction = ease };
        var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };

        _isModeAnimating = true;
        wAnim.Completed += (_, _) => _isModeAnimating = false;

        BeginAnimation(WidthProperty, wAnim);
        BeginAnimation(HeightProperty, hAnim);
        BeginAnimation(LeftProperty, lAnim);
        activePanel.BeginAnimation(OpacityProperty, fadeAnim);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _hoverCollapseTimer.Stop();
        SetExpandedMode(true);
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        _hoverCollapseTimer.Stop();
        _hoverCollapseTimer.Start();
    }

    private void IslandContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width;
        double h = e.NewSize.Height;
        if (w <= 0 || h <= 0) return;

        HudGeometryHelper.ApplyChamfer(IslandFrame, IslandContentClip, w, h, ChamferSize);
        HudGeometryHelper.ApplyCornerBrackets(TopLeftBracket, BottomRightBracket, w, h, ChamferSize);
        UpdatePosition(_lastMonitorDeviceName);
    }
}
