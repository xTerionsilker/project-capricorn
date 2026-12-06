using System;
using System.Collections.Generic;
using System.Windows;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

/// <summary>
/// WPF-реализация порта UI-оболочки, управляющая окнами Views и жизненным циклом Application.
/// </summary>
public sealed class WpfHudWindowHost : IHudWindowHost
{
    private SettingsWindow? _activeSettingsWindow;
    private CommandTerminalWindow? _activeTerminalWindow;
    private UpdateDialogWindow? _activeUpdateDialog;
    private MusicIslandWindow? _musicIslandWindow;
    private BatteryIslandWindow? _batteryIslandWindow;
    private PerformanceIslandWindow? _performanceIslandWindow;
    private SpeechTranscriptWindow? _transcriptWindow;
    private PowerTransitionOverlayWindow? _activePowerOverlayWindow;
    private readonly List<WinlockerOverlayWindow> _activeWinlockerWindows = [];
    private readonly IslandLayoutCoordinator _islandLayout = new();

    public void ApplyTransparency(bool islandsTransparent, bool windowsTransparent) =>
        App.ApplyTransparency(islandsTransparent, windowsTransparent);

    public void ApplyIslandAnchors(IslandAnchors anchors) => _islandLayout.SetAnchors(anchors);

    public void ShutdownApplication() => Application.Current?.Shutdown();

    public void EnsureMusicIslandCreated(IMusicMediaService musicService, ISoundPlayer soundService)
    {
        if (_musicIslandWindow is not null) return;
        _musicIslandWindow = new MusicIslandWindow(musicService, soundService);
        _islandLayout.Register(_musicIslandWindow);
    }

    public void UpdateMusicIsland(MusicTrackInfo? track, string? monitorDeviceName) =>
        _musicIslandWindow?.UpdateTrack(track, monitorDeviceName);

    public void UpdateMusicIslandPosition(string? monitorDeviceName) =>
        _islandLayout.Arrange(monitorDeviceName);

    public void HideMusicIsland() => _musicIslandWindow?.HideIsland();

    public void EnsureBatteryIslandCreated()
    {
        if (_batteryIslandWindow is not null) return;
        _batteryIslandWindow = new BatteryIslandWindow();
        _islandLayout.Register(_batteryIslandWindow);
    }

    public void UpdateBatteryIsland(IReadOnlyList<DeviceBatteryInfo> devices, string? monitorDeviceName) =>
        _batteryIslandWindow?.UpdateDevices(devices, monitorDeviceName);

    public void UpdateBatteryIslandPosition(string? monitorDeviceName) =>
        _islandLayout.Arrange(monitorDeviceName);

    public void HideBatteryIsland() => _batteryIslandWindow?.HideIsland();

    public void EnsurePerformanceIslandCreated()
    {
        if (_performanceIslandWindow is not null) return;
        _performanceIslandWindow = new PerformanceIslandWindow();
        _islandLayout.Register(_performanceIslandWindow);
    }

    public void UpdatePerformanceIsland(PerformanceSnapshot snapshot, string? monitorDeviceName) =>
        _performanceIslandWindow?.UpdateSnapshot(snapshot, monitorDeviceName);

    public void UpdatePerformanceIslandPosition(string? monitorDeviceName) =>
        _islandLayout.Arrange(monitorDeviceName);

    public void HidePerformanceIsland() => _performanceIslandWindow?.HideIsland();

    public void ShowTranscript(string engineLabel, (double Left, double Top, double Width, double Height)? anchor)
    {
        _transcriptWindow ??= new SpeechTranscriptWindow();
        if (anchor.HasValue)
        {
            var a = anchor.Value;
            _transcriptWindow.UpdatePosition(a.Left, a.Top, a.Width, a.Height);
        }
        _transcriptWindow.SetActive(true, engineLabel);
    }

    public void SetTranscriptText(string rawText) => _transcriptWindow?.SetTranscript(rawText);

    public void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight) =>
        _transcriptWindow?.UpdatePosition(petLeft, petTop, petWidth, petHeight);

    public void HideTranscript() => _transcriptWindow?.SetActive(false);

    public void ShowOrActivateSettingsWindow(SettingsWindowRequest r)
    {
        if (TryActivateExistingWindow(_activeSettingsWindow, restoreMinimized: true)) return;

        _activeSettingsWindow = new SettingsWindow(r);
        _activeSettingsWindow.Closed += (_, _) => _activeSettingsWindow = null;
        _activeSettingsWindow.Show();
        _activeSettingsWindow.Activate();
    }

    public void SyncSettingsWindowToggles(AppSettings settings) =>
        _activeSettingsWindow?.SyncToggleStates(settings);

    public void ShowOrActivateTerminalWindow(Func<string, bool> onExecuteCommand, ISoundPlayer soundService)
    {
        if (TryActivateExistingWindow(_activeTerminalWindow, restoreMinimized: true)) return;

        _activeTerminalWindow = new CommandTerminalWindow(onExecuteCommand, soundService);
        _activeTerminalWindow.Closed += (_, _) => _activeTerminalWindow = null;
        _activeTerminalWindow.Show();
        _activeTerminalWindow.Activate();
    }

    public void AppendTerminalOutput(string text) => _activeTerminalWindow?.AppendOutput(text);

    public void ShowOrActivateUpdateDialog(
        UpdateInfo updateInfo,
        IUpdateService updateService,
        ISoundPlayer soundService,
        Action<string> onSkipVersion,
        Action onBeforeRestart)
    {
        if (TryActivateExistingWindow(_activeUpdateDialog, restoreMinimized: false)) return;

        _activeUpdateDialog = new UpdateDialogWindow(
            updateInfo,
            updateService,
            onSkipVersion,
            () =>
            {
                _activeSettingsWindow?.Close();
                _activeTerminalWindow?.Close();
                onBeforeRestart();
            },
            soundService);
        _activeUpdateDialog.Closed += (_, _) => _activeUpdateDialog = null;
        _activeUpdateDialog.Show();
        _activeUpdateDialog.Activate();
    }

    private static bool TryActivateExistingWindow(Window? window, bool restoreMinimized)
    {
        if (window is null || !window.IsLoaded) return false;
        if (restoreMinimized && window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }
        window.Activate();
        return true;
    }

    public void ShowWinlockerOverlays(
        string? monitorDeviceName,
        string? selectedMonitorDeviceName,
        bool effectsOnSelectedMonitorOnly,
        string expectedPassword,
        ISoundPlayer soundService,
        Action onUnlocked)
    {
        CloseWinlockerOverlays();
        var monitors = DisplayMonitorHelper.GetMonitors();
        var selectedMonitor = DisplayMonitorHelper.ResolveMonitor(monitorDeviceName ?? selectedMonitorDeviceName);
        IReadOnlyList<DisplayMonitorInfo> targets = effectsOnSelectedMonitorOnly || monitors.Count == 0
            ? [selectedMonitor]
            : monitors;

        WinlockerOverlayWindow? primaryWindow = null;
        for (int i = 0; i < targets.Count; i++)
        {
            DisplayMonitorInfo m = targets[i];
            bool isPrimaryCard = targets.Count == 1
                || string.Equals(m.DeviceName, selectedMonitor.DeviceName, StringComparison.OrdinalIgnoreCase);

            var window = new WinlockerOverlayWindow(
                m.BoundsDip, expectedPassword, soundService, m.BoundsPx, isBlackoutOnly: !isPrimaryCard);

            window.Closed += (_, _) =>
            {
                if (_activeWinlockerWindows.Remove(window))
                {
                    CloseWinlockerOverlays();
                    onUnlocked();
                }
            };

            _activeWinlockerWindows.Add(window);
            if (isPrimaryCard && primaryWindow == null) primaryWindow = window;
            else window.Show();
        }
        primaryWindow?.Show();
    }

    public void CloseWinlockerOverlays()
    {
        if (_activeWinlockerWindows.Count == 0) return;
        var copy = _activeWinlockerWindows.ToArray();
        _activeWinlockerWindows.Clear();
        foreach (var window in copy)
        {
            try { window.ForceClose(); } catch { }
        }
    }

    public void ShowPowerTransitionOverlay(
        ScreenBounds? targetBounds,
        SystemPowerAction action,
        ISoundPlayer soundService,
        Action performPowerOperation)
    {
        if (_activePowerOverlayWindow != null) return;

        Rect bounds = targetBounds?.ToWpfRect() ?? new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        var overlay = new PowerTransitionOverlayWindow(bounds, action, soundService, performPowerOperation);
        overlay.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activePowerOverlayWindow, overlay))
            {
                _activePowerOverlayWindow = null;
            }
        };
        _activePowerOverlayWindow = overlay;
        overlay.Show();
    }

    public void CloseAllSecondaryWindows(bool includeSettingsAndTerminal = true)
    {
        CloseWinlockerOverlays();
        if (includeSettingsAndTerminal)
        {
            _activeSettingsWindow?.Close();
            _activeTerminalWindow?.Close();
        }
        _activeUpdateDialog?.Close();
        _activePowerOverlayWindow?.Close();
        _musicIslandWindow?.Close();
        _batteryIslandWindow?.Close();
        _performanceIslandWindow?.Close();
        _transcriptWindow?.Close();
        _transcriptWindow = null;
    }
}
