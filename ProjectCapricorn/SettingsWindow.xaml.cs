using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow : Window
{
    public static readonly double[] AllowedScales = [25, 50, 75, 100, 125, 150, 200, 250];
    public static readonly int[] AllowedTimeouts = [3, 5, 10];
    public static readonly ScreenGlitchLevel[] AllowedGlitchLevels =
    [
        ScreenGlitchLevel.Off,
        ScreenGlitchLevel.Weak,
        ScreenGlitchLevel.Medium,
        ScreenGlitchLevel.Strong,
        ScreenGlitchLevel.Horrible
    ];
    public static readonly string[] GlitchLevelLabels = ["Выкл", "Слабые", "Средние", "Сильные", "Ужасные"];
    public static readonly SpeechRecognitionEngine[] AllowedSpeechEngines =
    [
        SpeechRecognitionEngine.Vosk,
        SpeechRecognitionEngine.Whisper,
        SpeechRecognitionEngine.Sherpa
    ];
    public static readonly string[] SpeechEngineLabels = ["VOSK", "WHISPER", "SHERPA"];

    private readonly Action<double> _onScaleChanged;
    private readonly Action<int> _onTimeoutChanged;
    private readonly Action<ScreenGlitchLevel> _onGlitchLevelChanged;
    private readonly Action<SpeechRecognitionEngine> _onSpeechEngineChanged;
    private readonly Action<bool, double> _onSoundSettingsChanged;
    private readonly Action<bool> _onDiscordRpcChanged;
    private readonly Action<DiscordPresenceOptions>? _onDiscordOptionsChanged;
    private readonly Action<bool>? _onAutoCheckUpdatesChanged;
    private readonly Func<System.Threading.Tasks.Task<string>>? _onCheckUpdatesNow;
    private readonly Action<string?>? _onMicrophoneChanged;
    private readonly Action<string?>? _onMonitorChanged;
    private readonly Action<bool>? _onEffectsOnSelectedMonitorOnlyChanged;
    private readonly Func<bool, bool>? _onAutoStartChanged;
    private readonly Action? _onOpenCommandTerminal;
    private readonly Action? _onExitApp;
    private readonly SoundService? _sound;
    private readonly System.Collections.Generic.List<string?> _microphoneNames = [];
    private readonly System.Collections.Generic.List<string?> _monitorDeviceNames = [];
    private int _lastScaleIndex;
    private int _lastTimeoutIndex;
    private int _lastGlitchIndex;
    private int _lastSoundPercent;
    private bool _isInitialized;
    private bool _isClosing;
    private Views.HelpWindow? _activeHelpWindow;

    public SettingsWindow(
        double currentScale,
        int currentTimeout,
        ScreenGlitchLevel currentGlitchLevel,
        SpeechRecognitionEngine currentSpeechEngine,
        bool currentSoundEnabled,
        double currentSoundVolume,
        bool currentDiscordRpcEnabled,
        Action<double> onScaleChanged,
        Action<int> onTimeoutChanged,
        Action<ScreenGlitchLevel> onGlitchLevelChanged,
        Action<SpeechRecognitionEngine> onSpeechEngineChanged,
        Action<bool, double> onSoundSettingsChanged,
        Action<bool> onDiscordRpcChanged,
        SoundService? sound = null,
        bool currentAutoCheckUpdates = true,
        Action<bool>? onAutoCheckUpdatesChanged = null,
        Func<System.Threading.Tasks.Task<string>>? onCheckUpdatesNow = null,
        string? currentMicrophone = null,
        Action<string?>? onMicrophoneChanged = null,
        string? currentMonitor = null,
        Action<string?>? onMonitorChanged = null,
        bool currentEffectsOnSelectedMonitorOnly = false,
        Action<bool>? onEffectsOnSelectedMonitorOnlyChanged = null,
        bool currentAutoStart = false,
        Func<bool, bool>? onAutoStartChanged = null,
        Action? onOpenCommandTerminal = null,
        Action? onExitApp = null,
        DiscordPresenceOptions? currentDiscordOptions = null,
        Action<DiscordPresenceOptions>? onDiscordOptionsChanged = null)
    {
        InitializeComponent();
        VersionRun.Text = $" [{App.AppVersion}]";
        _onScaleChanged = onScaleChanged;
        _onTimeoutChanged = onTimeoutChanged;
        _onGlitchLevelChanged = onGlitchLevelChanged;
        _onSpeechEngineChanged = onSpeechEngineChanged;
        _onSoundSettingsChanged = onSoundSettingsChanged;
        _onDiscordRpcChanged = onDiscordRpcChanged;
        _onDiscordOptionsChanged = onDiscordOptionsChanged;
        _onAutoCheckUpdatesChanged = onAutoCheckUpdatesChanged;
        _onCheckUpdatesNow = onCheckUpdatesNow;
        _onMicrophoneChanged = onMicrophoneChanged;
        _onMonitorChanged = onMonitorChanged;
        _onEffectsOnSelectedMonitorOnlyChanged = onEffectsOnSelectedMonitorOnlyChanged;
        _onAutoStartChanged = onAutoStartChanged;
        _onOpenCommandTerminal = onOpenCommandTerminal;
        _onExitApp = onExitApp;
        _sound = sound;

        ScaleSlider.Maximum = AllowedScales.Length - 1;
        int scaleIndex = Array.IndexOf(AllowedScales, currentScale);
        if (scaleIndex < 0) scaleIndex = 3;
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";

        TimeoutSlider.Maximum = AllowedTimeouts.Length - 1;
        int timeoutIndex = Array.IndexOf(AllowedTimeouts, currentTimeout);
        if (timeoutIndex < 0) timeoutIndex = 1;
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = $"[{AllowedTimeouts[timeoutIndex]} сек]";

        GlitchSlider.Maximum = AllowedGlitchLevels.Length - 1;
        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, currentGlitchLevel);
        if (glitchIndex < 0) glitchIndex = 0;
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";

        SpeechEngineComboBox.ItemsSource = SpeechEngineLabels;
        int speechIndex = Array.IndexOf(AllowedSpeechEngines, currentSpeechEngine);
        SpeechEngineComboBox.SelectedIndex = speechIndex >= 0 ? speechIndex : 0;

        SoundEnabledCheckBox.IsChecked = currentSoundEnabled;
        int volumePercent = (int)Math.Round(Math.Clamp(currentSoundVolume, 0.0, 1.0) * 100);
        SoundVolumeSlider.Value = volumePercent;
        SoundVolumeLabel.Text = currentSoundEnabled ? $"[{volumePercent}%]" : "[MUTE]";
        DiscordRpcCheckBox.IsChecked = currentDiscordRpcEnabled;
        var discordOptions = currentDiscordOptions ?? new DiscordPresenceOptions();
        DiscordShowTrackCheckBox.IsChecked = discordOptions.ShowTrack;
        DiscordShowTimestampsCheckBox.IsChecked = discordOptions.ShowTimestamps;
        DiscordShowSpeechEngineCheckBox.IsChecked = discordOptions.ShowSpeechEngine;
        DiscordShowVersionCheckBox.IsChecked = discordOptions.ShowVersion;
        DiscordShowDownloadButtonCheckBox.IsChecked = discordOptions.ShowDownloadButton;
        DiscordShowAssetsCheckBox.IsChecked = discordOptions.ShowAssets;
        UpdateDiscordElementsAvailability();
        AutoUpdateCheckBox.IsChecked = currentAutoCheckUpdates;
        AutoStartCheckBox.IsChecked = currentAutoStart;
        EffectsSelectedMonitorCheckBox.IsChecked = currentEffectsOnSelectedMonitorOnly;
        InitializeMicrophoneAndMonitorSelectors(currentMicrophone, currentMonitor);

        _lastScaleIndex = scaleIndex;
        _lastTimeoutIndex = timeoutIndex;
        _lastGlitchIndex = glitchIndex;
        _lastSoundPercent = volumePercent;
        _isInitialized = true;

        Loaded += (_, _) =>
        {
            PlayGlitchOpenAnimation();
            (SettingsTabControl.SelectedItem as UIElement)?.Focus();
        };
    }

    private void PlayGlitchOpenAnimation()
    {
        _sound?.Play(SoundEffect.UiOpen);
        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        BeginAnimation(OpacityProperty, opAnim);
        WindowTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, xAnim);
        WindowScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, yAnim);
    }

    private void PlayGlitchCloseAnimation(Action onComplete)
    {
        _sound?.Play(SoundEffect.UiClose);
        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        opAnim.Completed += (_, _) => onComplete();

        BeginAnimation(OpacityProperty, opAnim);
        WindowTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, xAnim);
        WindowScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, yAnim);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        bool isAppShuttingDown = Application.Current?.Dispatcher.HasShutdownStarted == true;
        if (!_isClosing && !isAppShuttingDown)
        {
            e.Cancel = true;
            _isClosing = true;
            PlayGlitchCloseAnimation(() => Close());
            return;
        }
        base.OnClosing(e);
    }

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
            TimeoutLabel.Text = $"[{timeout} сек]";
            _onTimeoutChanged(timeout);
        }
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

    private void SoundEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        bool enabled = SoundEnabledCheckBox.IsChecked == true;
        if (!enabled) _sound?.Play(SoundEffect.UiClick);
        NotifySoundChanged();
        if (enabled) _sound?.Play(SoundEffect.UiClick);
    }

    private void DiscordRpcCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdateDiscordElementsAvailability();
        _onDiscordRpcChanged(DiscordRpcCheckBox.IsChecked == true);
    }

    private void DiscordOptionCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdateDiscordElementsAvailability();
        _onDiscordOptionsChanged?.Invoke(ReadDiscordOptions());
    }

    private void UpdateDiscordElementsAvailability()
    {
        bool rpcEnabled = DiscordRpcCheckBox.IsChecked == true;
        DiscordElementsPanel.IsEnabled = rpcEnabled;
        DiscordShowTimestampsCheckBox.IsEnabled = DiscordShowTrackCheckBox.IsChecked == true;
    }

    private DiscordPresenceOptions ReadDiscordOptions() => new(
        DiscordShowTrackCheckBox.IsChecked == true,
        DiscordShowTimestampsCheckBox.IsChecked == true,
        DiscordShowSpeechEngineCheckBox.IsChecked == true,
        DiscordShowVersionCheckBox.IsChecked == true,
        DiscordShowDownloadButtonCheckBox.IsChecked == true,
        DiscordShowAssetsCheckBox.IsChecked == true);

    private void AutoUpdateCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onAutoCheckUpdatesChanged?.Invoke(AutoUpdateCheckBox.IsChecked == true);
    }

    private void AutoStartCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        bool desired = AutoStartCheckBox.IsChecked == true;
        if (_onAutoStartChanged != null && !_onAutoStartChanged(desired))
        {
            _isInitialized = false;
            AutoStartCheckBox.IsChecked = !desired;
            _isInitialized = true;
        }
    }

    private const string TrelloBoardUrl = "https://trello.com/b/9HtHksWT/project-capricorn";

    private void OpenTerminalButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _onOpenCommandTerminal?.Invoke();
    }

    private void OpenTrelloButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(TrelloBoardUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            UpdateStatusText.Visibility = Visibility.Visible;
            UpdateStatusText.Text = $"Не удалось открыть Trello: {ex.Message}";
        }
    }

    private void InitializeMicrophoneAndMonitorSelectors(string? currentMicrophone, string? currentMonitor)
    {
        var micLabels = new System.Collections.Generic.List<string> { "По умолчанию" };
        _microphoneNames.Clear();
        _microphoneNames.Add(null);

        int selectedMicIdx = 0;
        foreach (var dev in AudioDeviceHelper.GetInputDevices())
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

    private void MicrophoneComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int idx = MicrophoneComboBox.SelectedIndex;
        if (idx >= 0 && idx < _microphoneNames.Count)
        {
            _sound?.Play(SoundEffect.UiClick);
            _onMicrophoneChanged?.Invoke(_microphoneNames[idx]);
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

    private void SettingsTabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized || !ReferenceEquals(e.OriginalSource, SettingsTabControl)) return;
        _sound?.Play(SoundEffect.TabSwitch);
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_onCheckUpdatesNow == null) return;
        _sound?.Play(SoundEffect.UiClick);
        CheckUpdatesBtn.IsEnabled = false;
        UpdateStatusText.Visibility = Visibility.Visible;
        UpdateStatusText.Text = "Проверка релизов GitHub...";
        try
        {
            UpdateStatusText.Text = await _onCheckUpdatesNow();
        }
        finally
        {
            CheckUpdatesBtn.IsEnabled = true;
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

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is System.Windows.Controls.ComboBox combo && combo.IsDropDownOpen)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _sound?.Play(SoundEffect.UiClick);
            Close();
            return;
        }

        if (Keyboard.FocusedElement is System.Windows.Controls.TabItem)
        {
            HandleTabItemKeyDown(e);
            return;
        }

        HandleContentKeyDown(e);
    }

    private void HandleTabItemKeyDown(KeyEventArgs e)
    {
        int count = SettingsTabControl.Items.Count;
        if (count == 0) return;

        if (e.Key is Key.Up or Key.Down)
        {
            int delta = e.Key == Key.Down ? 1 : -1;
            int nextIndex = (SettingsTabControl.SelectedIndex + delta + count) % count;
            SettingsTabControl.SelectedIndex = nextIndex;
            Dispatcher.BeginInvoke(() => (SettingsTabControl.SelectedItem as UIElement)?.Focus());
            e.Handled = true;
        }
        else if (e.Key is Key.Right or Key.Enter)
        {
            if (SettingsTabControl.SelectedContent is UIElement content)
            {
                content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                _sound?.Play(SoundEffect.UiTick);
            }
            e.Handled = true;
        }
    }

    private void HandleContentKeyDown(KeyEventArgs e)
    {
        var focused = Keyboard.FocusedElement as DependencyObject;
        if (focused == null) return;

        if (e.Key is Key.Up or Key.Down)
        {
            var direction = e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous;
            (focused as UIElement)?.MoveFocus(new TraversalRequest(direction));
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Right && focused is System.Windows.Controls.Button)
        {
            (focused as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Left && focused is not System.Windows.Controls.Slider)
        {
            if (focused is System.Windows.Controls.Button btn && ReferenceEquals(btn.Name, "ExitButton"))
            {
                (focused as UIElement)?.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
            }
            else
            {
                (SettingsTabControl.SelectedItem as UIElement)?.Focus();
            }
            _sound?.Play(SoundEffect.UiTick);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            if (focused is System.Windows.Controls.CheckBox checkBox)
            {
                checkBox.IsChecked = !(checkBox.IsChecked == true);
                e.Handled = true;
            }
            else if (focused is System.Windows.Controls.ComboBox comboBox)
            {
                comboBox.IsDropDownOpen = true;
                e.Handled = true;
            }
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        Close();
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_activeHelpWindow != null && _activeHelpWindow.IsLoaded)
        {
            if (_activeHelpWindow.WindowState == WindowState.Minimized)
            {
                _activeHelpWindow.WindowState = WindowState.Normal;
            }
            _activeHelpWindow.Activate();
            return;
        }

        _activeHelpWindow = new Views.HelpWindow(_sound);
        _activeHelpWindow.Closed += (_, _) => _activeHelpWindow = null;
        _activeHelpWindow.Show();
        _activeHelpWindow.Activate();
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _isClosing = true;
        Close();
        if (_onExitApp != null)
        {
            _onExitApp();
        }
        else
        {
            Application.Current.Shutdown();
        }
    }
}
