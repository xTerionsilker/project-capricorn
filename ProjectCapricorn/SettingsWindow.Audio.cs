using System;
using System.Windows;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void InitializeMicrophoneSelector(string? currentMicrophone)
    {
        var micLabels = new System.Collections.Generic.List<string> { "По умолчанию" };
        _microphoneNames.Clear();
        _microphoneNames.Add(null);

        int selectedMicIdx = 0;
        foreach (var dev in AudioInputDeviceHelper.GetInputDevices())
        {
            _microphoneNames.Add(dev.ProductName);
            micLabels.Add(dev.ProductName);
            if (!string.IsNullOrWhiteSpace(currentMicrophone)
                && string.Equals(dev.ProductName, currentMicrophone, StringComparison.OrdinalIgnoreCase))
            {
                selectedMicIdx = micLabels.Count - 1;
            }
        }
        MicrophoneComboBox.ItemsSource = micLabels;
        MicrophoneComboBox.SelectedIndex = selectedMicIdx;
    }

    private void SpeechEngineComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int index = SpeechEngineComboBox.SelectedIndex;
        if (index >= 0 && index < AllowedSpeechEngines.Length)
        {
            _sound?.Play(SoundEffect.UiClick);
            _onSpeechEngineChanged(AllowedSpeechEngines[index]);
        }
    }

    private void VoiceFuzzyCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onVoiceFuzzyMatchingChanged?.Invoke(VoiceFuzzyCheckBox.IsChecked == true);
    }

    private void SoundEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        bool enabled = SoundEnabledCheckBox.IsChecked == true;
        if (!enabled) _sound?.Play(SoundEffect.UiClick);
        NotifySoundChanged();
        if (enabled) _sound?.Play(SoundEffect.UiClick);
    }

    private void MicrophoneComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int idx = MicrophoneComboBox.SelectedIndex;
        if (idx >= 0 && idx < _microphoneNames.Count)
        {
            _sound?.Play(SoundEffect.UiClick);
            string? selectedMic = _microphoneNames[idx];
            _onMicrophoneChanged?.Invoke(selectedMic);
            if (_micMonitor.IsRunning)
            {
                StartMicrophoneTest(selectedMic);
            }
        }
    }

    private void SoundVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int percent = (int)Math.Round(e.NewValue);
        NotifySoundChanged();
        if (percent != _lastSoundPercent)
        {
            _lastSoundPercent = percent;
            _sound?.Play(SoundEffect.UiTick);
        }
    }

    private void NotifySoundChanged()
    {
        bool enabled = SoundEnabledCheckBox.IsChecked == true;
        int percent = (int)Math.Round(SoundVolumeSlider.Value);
        SoundVolumeLabel.Text = enabled ? $"[{percent}%]" : "[MUTE]";
        _onSoundSettingsChanged(enabled, percent / 100.0);
    }

    private void MicrophoneGainSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int percent = (int)Math.Round(e.NewValue);
        MicrophoneGainLabel.Text = $"[{percent}%]";
        float gain = SpeechAudioPipeline.ClampMicrophoneGain(percent / 100.0);
        _micMonitor.Gain = gain;
        _onMicrophoneGainChanged?.Invoke(gain);
        if (percent != _lastMicGainPercent)
        {
            _lastMicGainPercent = percent;
            _sound?.Play(SoundEffect.UiTick);
        }
    }

    private void MicrophoneTestButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_micMonitor.IsRunning)
        {
            StopMicrophoneTest();
            return;
        }

        int idx = MicrophoneComboBox.SelectedIndex;
        string? selectedMic = idx >= 0 && idx < _microphoneNames.Count ? _microphoneNames[idx] : null;
        StartMicrophoneTest(selectedMic);
    }

    private void StartMicrophoneTest(string? selectedMic)
    {
        int deviceNumber = AudioInputDeviceHelper.ResolveDeviceIndex(selectedMic);
        float gain = SpeechAudioPipeline.ClampMicrophoneGain(MicrophoneGainSlider.Value / 100.0);
        if (_micMonitor.TryStart(deviceNumber, gain, out string? errorMessage))
        {
            MicrophoneTestButton.Content = "[ОСТАНОВИТЬ ТЕСТ]";
            MicrophoneTestButton.Foreground = CapriPalette.NeonGreen;
            MicrophoneTestButton.BorderBrush = CapriPalette.NeonGreen;
            MicrophoneTestStatusText.Text = "Прослушивание активно — говори в микрофон";
            MicrophoneTestStatusText.Foreground = CapriPalette.NeonGreen;
        }
        else
        {
            StopMicrophoneTest();
            MicrophoneTestStatusText.Text = $"Ошибка проверки: {errorMessage ?? "устройство недоступно"}";
            MicrophoneTestStatusText.Foreground = CapriPalette.HazardRed;
        }
    }

    private void StopMicrophoneTest()
    {
        _micMonitor.Stop();
        MicrophoneLevelBar.Value = 0;
        MicrophoneTestButton.Content = "[ПРОВЕРИТЬ МИКРОФОН]";
        MicrophoneTestButton.Foreground = CapriPalette.ElectricBlue;
        MicrophoneTestButton.BorderBrush = CapriPalette.ElectricBlue;
        MicrophoneTestStatusText.Text = "Нажми для проверки — услышишь свой голос с текущим усилением";
        MicrophoneTestStatusText.Foreground = CapriPalette.MutedBlue;
    }

    private void OnMicrophoneMonitorLevelChanged(float peakLevel)
    {
        if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
        {
            _ = Dispatcher.BeginInvoke(() =>
            {
                if (_micMonitor.IsRunning)
                {
                    MicrophoneLevelBar.Value = Math.Clamp(peakLevel * 100.0, 0.0, 100.0);
                }
            });
        }
    }
}
