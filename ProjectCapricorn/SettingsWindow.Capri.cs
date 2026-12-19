using System;
using System.Windows;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedScales.Length)
        {
            if (index != _lastScaleIndex)
            {
                _lastScaleIndex = index;
                _sound?.Play(SoundEffect.UiTick);
            }
            double scale = AllowedScales[index];
            ScaleLabel.Text = $"[{scale}%]";
            _onScaleChanged(scale);
        }
    }

    private void TimeoutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedTimeouts.Length)
        {
            if (index != _lastTimeoutIndex)
            {
                _lastTimeoutIndex = index;
                _sound?.Play(SoundEffect.UiTick);
            }
            int timeout = AllowedTimeouts[index];
            TimeoutLabel.Text = FormatTimeoutLabel(timeout);
            _onTimeoutChanged(timeout);
        }
    }

    public static string FormatTimeoutLabel(int timeoutSeconds) =>
        timeoutSeconds == 0 ? "[∞]" : $"[{timeoutSeconds} сек]";

    private void FocusModeEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onFocusModeChanged?.Invoke(FocusModeEnabledCheckBox.IsChecked == true);
    }

    private void SelfReminderEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        bool enabled = SelfReminderEnabledCheckBox.IsChecked == true;
        SelfReminderMinSlider.IsEnabled = enabled;
        SelfReminderMaxSlider.IsEnabled = enabled;
        NotifySelfReminderChanged();
    }

    private void SelfReminderSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int minVal = (int)Math.Round(SelfReminderMinSlider.Value);
        int maxVal = (int)Math.Round(SelfReminderMaxSlider.Value);

        if (ReferenceEquals(sender, SelfReminderMinSlider) && minVal > maxVal)
        {
            SelfReminderMaxSlider.Value = minVal;
            maxVal = minVal;
        }
        else if (ReferenceEquals(sender, SelfReminderMaxSlider) && maxVal < minVal)
        {
            SelfReminderMinSlider.Value = maxVal;
            minVal = maxVal;
        }

        SelfReminderMinLabel.Text = $"[{minVal} мин]";
        SelfReminderMaxLabel.Text = $"[{maxVal} мин]";
        _sound?.Play(SoundEffect.UiTick);
        NotifySelfReminderChanged();
    }

    private void NotifySelfReminderChanged()
    {
        bool enabled = SelfReminderEnabledCheckBox.IsChecked == true;
        int minVal = (int)Math.Round(SelfReminderMinSlider.Value);
        int maxVal = (int)Math.Round(SelfReminderMaxSlider.Value);
        _onSelfReminderChanged?.Invoke(enabled, minVal, maxVal);
        SyncReminderCountdownTimer();
    }

    private void SyncReminderCountdownTimer()
    {
        UpdateReminderCountdownLabel();
        bool shouldRun = SettingsTabControl.SelectedIndex == 0
            && SelfReminderEnabledCheckBox.IsChecked == true
            && _getRemainingSelfReminderTime != null;
        if (shouldRun)
        {
            if (!_reminderCountdownTimer.IsEnabled) _reminderCountdownTimer.Start();
        }
        else
        {
            _reminderCountdownTimer.Stop();
        }
    }

    private void UpdateReminderCountdownLabel()
    {
        bool enabled = SelfReminderEnabledCheckBox.IsChecked == true;
        string text = FormatRemainingReminderTime(_getRemainingSelfReminderTime?.Invoke(), enabled);
        if (text == _lastCountdownText) return;
        _lastCountdownText = text;
        SelfReminderCountdownLabel.Text = text;
    }

    public static string FormatRemainingReminderTime(TimeSpan? remaining, bool enabled)
    {
        if (!enabled) return "[отключено]";
        if (remaining is not { } span) return "[ожидание…]";
        if (span <= TimeSpan.Zero) return "[скоро]";
        int totalSeconds = (int)Math.Ceiling(span.TotalSeconds);
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;
        return hours > 0
            ? $"[через {hours:D2}:{minutes:D2}:{seconds:D2}]"
            : $"[через {minutes:D2}:{seconds:D2}]";
    }
}
