using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class PerformanceIslandWindow : Window, IIslandLayoutParticipant
{
    private const double ChamferSize = 9.0;
    private const double CompactHeight = 48.0;
    private const double ExpandedHeight = 128.0;
    private const double MeterBarMaxWidth = 150.0;
    private const int HistoryLimit = 24;

    private readonly IslandHoverController _hoverController;
    private readonly List<double> _cpuHistory = [];
    private string? _lastMonitorDeviceName;
    private bool _isExpanded;
    private bool _isHiding;
    private bool _lastOverheated;

    public string LayoutKey => "performance";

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

    public PerformanceIslandWindow()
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

    public void UpdateSnapshot(PerformanceSnapshot snapshot, string? monitorDeviceName)
    {
        _lastMonitorDeviceName = monitorDeviceName;

        CpuText.Text = $"{snapshot.CpuPercent:F0}%";
        GpuText.Text = snapshot.GpuPercent is null ? "—" : $"{snapshot.GpuPercent.Value:F0}%";
        RamText.Text = $"{snapshot.RamPercent:F0}%";
        DiskText.Text = $"{snapshot.DiskPercent:F0}%";
        NetText.Text = $"↓{FormatCompactRate(snapshot.DownloadKbps)}";
        TempText.Text = PerformanceService.FormatTemperature(snapshot.TemperatureC);

        ExpandedCpuText.Text = $"{snapshot.CpuPercent:F0}%";
        ExpandedRamText.Text = $"{snapshot.RamUsedGb:F1}/{snapshot.RamTotalGb:F1} ГБ";
        ExpandedDiskText.Text = $"{snapshot.DiskUsedGb:F1}/{snapshot.DiskTotalGb:F1} ГБ";
        AnimateBarWidth(CpuBar, MeterBarMaxWidth * Math.Clamp(snapshot.CpuPercent / 100.0, 0.0, 1.0));
        AnimateBarWidth(RamBar, MeterBarMaxWidth * Math.Clamp(snapshot.RamPercent / 100.0, 0.0, 1.0));
        AnimateBarWidth(DiskBar, MeterBarMaxWidth * Math.Clamp(snapshot.DiskPercent / 100.0, 0.0, 1.0));

        if (snapshot.IsOverheated != _lastOverheated)
        {
            _lastOverheated = snapshot.IsOverheated;
            WindowAnimationHelper.TriggerGlitch(this);
        }

        Brush statusBrush = snapshot.IsOverheated ? CapriPalette.HazardRed : CapriPalette.NeonGreen;
        AlertBadge.Visibility = snapshot.IsOverheated ? Visibility.Visible : Visibility.Collapsed;
        ExpandedStatusBadge.Text = snapshot.IsOverheated ? "[HOT]" : "[OK]";
        ExpandedStatusBadge.Foreground = statusBrush;
        CompactStatusBadge.Text = snapshot.IsOverheated ? "[HOT]" : "[OK]";
        CompactStatusBadge.Foreground = statusBrush;
        SpineBar.Fill = statusBrush;

        _cpuHistory.Add(snapshot.CpuPercent);
        if (_cpuHistory.Count > HistoryLimit) _cpuHistory.RemoveAt(0);
        UpdateSparkline();

        LayoutChanged?.Invoke(this, EventArgs.Empty);
        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
            WindowAnimationHelper.PlayIslandBoot(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale);
        }
    }

    public void HideIsland()
    {
        if (!IsVisible || _isHiding) return;
        _hoverController.CancelPendingCollapse();
        _isHiding = true;
        WindowAnimationHelper.PlayIslandShutdown(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale, () =>
        {
            if (!_isHiding) return;
            _isHiding = false;
            SetExpandedMode(false);
            Hide();
        });
    }

    // Бары догоняют новое значение опроса плавным движением, а не скачком;
    // цифры при этом обновляются мгновенно — HUD-скореесть важнее.
    private void AnimateBarWidth(FrameworkElement bar, double target)
    {
        if (WindowAnimationHelper.AreEffectsSuppressed)
        {
            bar.BeginAnimation(WidthProperty, null);
            bar.Width = target;
            return;
        }

        bar.BeginAnimation(WidthProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        });
    }

    private static string FormatCompactRate(double kbps) =>
        string.Format(CultureInfo.InvariantCulture,
            kbps >= 10000 ? "{0:F0}M" : kbps >= 1000 ? "{0:F1}M" : "{0:F0}K",
            kbps >= 1000 ? kbps / 1000 : kbps);

    private void UpdateSparkline()
    {
        double width = GraphCanvas.ActualWidth > 0 ? GraphCanvas.ActualWidth : 142.0;
        double height = GraphCanvas.ActualHeight > 0 ? GraphCanvas.ActualHeight : 44.0;
        if (_cpuHistory.Count == 0)
        {
            CpuSparkline.Points = [];
            return;
        }

        double step = _cpuHistory.Count > 1 ? width / (_cpuHistory.Count - 1) : 0;
        var points = new PointCollection(_cpuHistory.Count);
        for (int i = 0; i < _cpuHistory.Count; i++)
        {
            double y = height - Math.Clamp(_cpuHistory[i] / 100.0, 0.0, 1.0) * (height - 2.0) - 1.0;
            points.Add(new Point(i * step, y));
        }
        CpuSparkline.Points = points;
    }

    private void SetExpandedMode(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;

        double targetHeight = expanded ? ExpandedHeight : CompactHeight;
        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
        if (expanded) UpdateSparkline();

        FrameworkElement panel = expanded ? ExpandedPanel : CompactPanel;
        if (!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(HeightProperty, null);
            panel.BeginAnimation(OpacityProperty, null);
            Height = targetHeight;
            panel.Opacity = 1.0;
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var hAnim = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var fade = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };

        BeginAnimation(HeightProperty, hAnim);
        panel.BeginAnimation(OpacityProperty, fade);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e) => _hoverController.HandleHoverEnter();

    private void Window_MouseLeave(object sender, MouseEventArgs e) => _hoverController.HandleHoverLeave();

    private void IslandContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        HudGeometryHelper.ApplyIslandChrome(IslandFrame, IslandContentClip, TopLeftBracket, BottomRightBracket, e.NewSize.Width, e.NewSize.Height, ChamferSize);
        LayoutChanged?.Invoke(this, EventArgs.Empty);
        UpdateSparkline();
    }
}
