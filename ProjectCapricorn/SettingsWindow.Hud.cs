using System;
using System.Windows;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void InitializeMonitorSelector(string? currentMonitor)
    {
        var monitors = DisplayMonitorHelper.GetMonitors();
        var monLabels = new System.Collections.Generic.List<string>(monitors.Count);
        _monitorDeviceNames.Clear();
        int selectedMonIdx = 0;
        var resolved = DisplayMonitorHelper.ResolveMonitor(currentMonitor, monitors);
        for (int i = 0; i < monitors.Count; i++)
        {
            _monitorDeviceNames.Add(monitors[i].DeviceName);
            monLabels.Add(monitors[i].DisplayLabel);
            if (string.Equals(monitors[i].DeviceName, resolved.DeviceName, StringComparison.OrdinalIgnoreCase))
            {
                selectedMonIdx = i;
            }
        }
        MonitorComboBox.ItemsSource = monLabels;
        if (monLabels.Count > 0) MonitorComboBox.SelectedIndex = selectedMonIdx;
    }

    private void GlitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedGlitchLevels.Length)
        {
            if (index != _lastGlitchIndex)
            {
                _lastGlitchIndex = index;
                _sound?.Play(SoundEffect.UiTick);
            }
            ScreenGlitchLevel level = AllowedGlitchLevels[index];
            GlitchLabel.Text = $"[{GlitchLevelLabels[index]}]";
            _onGlitchLevelChanged(level);
        }
    }

    private void MonitorComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int idx = MonitorComboBox.SelectedIndex;
        if (idx >= 0 && idx < _monitorDeviceNames.Count)
        {
            _sound?.Play(SoundEffect.UiClick);
            _onMonitorChanged?.Invoke(_monitorDeviceNames[idx]);
        }
    }

    private void EffectsSelectedMonitorCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onEffectsOnSelectedMonitorOnlyChanged?.Invoke(EffectsSelectedMonitorCheckBox.IsChecked == true);
    }

    private void MusicIslandEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onMusicIslandChanged?.Invoke(MusicIslandEnabledCheckBox.IsChecked == true);
    }

    private void BatteryIslandEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        bool enabled = BatteryIslandEnabledCheckBox.IsChecked == true;
        BatteryThresholdComboBox.IsEnabled = enabled;
        int threshold = GetSelectedBatteryThreshold();
        _onBatteryIslandChanged?.Invoke(enabled, threshold);
    }

    private void BatteryThresholdComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        bool enabled = BatteryIslandEnabledCheckBox.IsChecked == true;
        _onBatteryIslandChanged?.Invoke(enabled, GetSelectedBatteryThreshold());
    }

    private void PerformanceIslandEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onPerformanceIslandChanged?.Invoke(PerformanceIslandEnabledCheckBox.IsChecked == true);
    }

    private void IslandAnchorComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onIslandAnchorsChanged?.Invoke(GetSelectedIslandAnchors());
    }

    private IslandAnchors GetSelectedIslandAnchors() => new(
        GetSelectedAnchor(MusicAnchorComboBox.SelectedIndex),
        GetSelectedAnchor(BatteryAnchorComboBox.SelectedIndex),
        GetSelectedAnchor(PerformanceAnchorComboBox.SelectedIndex));

    private static IslandAnchor GetSelectedAnchor(int index) =>
        index >= 0 && index < IslandAnchorInfo.All.Count
            ? IslandAnchorInfo.All[index]
            : IslandAnchor.TopRight;

    private static int GetAnchorIndex(IslandAnchor anchor)
    {
        IReadOnlyList<IslandAnchor> all = IslandAnchorInfo.All;
        int index = all.ToList().IndexOf(anchor);
        if (index < 0)
            throw new ArgumentOutOfRangeException(nameof(anchor), anchor, "Неизвестная точка крепления островка.");
        return index;
    }

    private int GetSelectedBatteryThreshold()
    {
        int idx = BatteryThresholdComboBox.SelectedIndex;
        return idx >= 0 && idx < AllowedBatteryThresholds.Length ? AllowedBatteryThresholds[idx] : 20;
    }

    private void IslandsTransparentCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onIslandsTransparentChanged?.Invoke(IslandsTransparentCheckBox.IsChecked == true);
    }

    private void WindowsTransparentCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onWindowsTransparentChanged?.Invoke(WindowsTransparentCheckBox.IsChecked == true);
    }
}
