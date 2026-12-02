using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "_activeHelpWindow manages its own lifecycle via Closed.")]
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
        SpeechRecognitionEngine.Sherpa,
        SpeechRecognitionEngine.GigaAM
    ];
    public static readonly string[] SpeechEngineLabels = ["VOSK", "WHISPER", "SHERPA", "GIGAAM-V4"];
    public static readonly MusicProvider[] AllowedMusicProviders =
    [
        MusicProvider.Spotify,
        MusicProvider.YouTubeMusic
    ];
    public static readonly string[] MusicProviderLabels = ["Spotify", "YouTube Music"];

    public static readonly int[] AllowedBatteryThresholds = [10, 15, 20, 30];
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
    private readonly Action<bool>? _onMusicIslandChanged;
    private readonly Action<MusicProvider>? _onMusicProviderChanged;
    private readonly Action<bool, int>? _onBatteryIslandChanged;
    private readonly Action<bool>? _onIslandsTransparentChanged;
    private readonly Action<bool>? _onWindowsTransparentChanged;
    private readonly Action<bool, int, int>? _onSelfReminderChanged;
    private readonly Func<bool, bool>? _onAutoStartChanged;
    private readonly Func<System.Collections.Generic.IReadOnlyList<UsbDriveInfo>>? _getRemovableDrives;
    private readonly Func<UsbDriveInfo?, bool>? _onUsbTriggerSaved;
    private readonly Action? _onOpenCommandTerminal;
    private readonly Action? _onExitApp;
    private readonly Action<bool>? _onResourceLimitChanged;
    private readonly Action<System.Collections.Generic.List<SettingKeybind>>? _onKeybindsChanged;
    private readonly Func<System.Collections.Generic.IReadOnlyCollection<Guid>>? _getFailedBindIds;
    private readonly Func<TimeSpan?>? _getRemainingSelfReminderTime;
    private readonly Action? _onFullUninstallRequested;
    private readonly System.Windows.Threading.DispatcherTimer _reminderCountdownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _lastCountdownText = string.Empty;
    private readonly System.Collections.Generic.List<SettingKeybind> _keybinds = [];
    private static readonly BindableSetting[] AllBindableSettings = Enum.GetValues<BindableSetting>();
    private bool _isCapturingKeybind;
    private ModifierKeys _capturedModifiers;
    private Key _capturedKey;
    private readonly ISoundPlayer? _sound;
    private readonly ICapriPrankService? _prankService;
    private readonly Func<CapriPrankType, bool>? _onTriggerPrank;
    private readonly Action<PrankOptions>? _onPrankOptionsChanged;
    private readonly Func<AppSettings>? _onResetAllSettings;
    private readonly System.Collections.Generic.List<string?> _microphoneNames = [];
    private readonly System.Collections.Generic.List<string?> _monitorDeviceNames = [];
    private readonly System.Collections.Generic.List<UsbDriveInfo?> _usbDrives = [];
    private string? _savedUsbSerial;
    private string? _savedUsbLabel;
    private int _lastScaleIndex;
    private int _lastTimeoutIndex;
    private int _lastGlitchIndex;
    private int _lastSoundPercent;
    private bool _isInitialized;
    private bool _isExiting;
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
        ISoundPlayer? sound = null,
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
        Action<DiscordPresenceOptions>? onDiscordOptionsChanged = null,
        bool currentMusicIslandEnabled = true,
        Action<bool>? onMusicIslandChanged = null,
        bool currentBatteryIslandEnabled = true,
        int currentBatteryLowThreshold = 20,
        Action<bool, int>? onBatteryIslandChanged = null,
        bool currentIslandsTransparent = false,
        Action<bool>? onIslandsTransparentChanged = null,
        bool currentWindowsTransparent = false,
        Action<bool>? onWindowsTransparentChanged = null,
        MusicProvider currentMusicProvider = MusicProvider.Spotify,
        Action<MusicProvider>? onMusicProviderChanged = null,
        bool currentSelfReminderEnabled = true,
        int currentSelfReminderMinMinutes = 10,
        int currentSelfReminderMaxMinutes = 30,
        Action<bool, int, int>? onSelfReminderChanged = null,
        ICapriPrankService? prankService = null,
        bool currentResourceLimitEnabled = false,
        Action<bool>? onResourceLimitChanged = null,
        System.Collections.Generic.IReadOnlyList<SettingKeybind>? currentKeybinds = null,
        Action<System.Collections.Generic.List<SettingKeybind>>? onKeybindsChanged = null,
        Func<System.Collections.Generic.IReadOnlyCollection<Guid>>? getFailedBindIds = null,
        Func<TimeSpan?>? getRemainingSelfReminderTime = null,
        Action? onFullUninstallRequested = null,
        Func<CapriPrankType, bool>? onTriggerPrank = null,
        string? currentUsbTriggerSerial = null,
        string? currentUsbTriggerLabel = null,
        Func<System.Collections.Generic.IReadOnlyList<UsbDriveInfo>>? getRemovableDrives = null,
        Func<UsbDriveInfo?, bool>? onUsbTriggerSaved = null,
        PrankOptions? currentPrankOptions = null,
        Action<PrankOptions>? onPrankOptionsChanged = null,
        Func<AppSettings>? onResetAllSettings = null)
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
        _onMusicIslandChanged = onMusicIslandChanged;
        _onMusicProviderChanged = onMusicProviderChanged;
        _onBatteryIslandChanged = onBatteryIslandChanged;
        _onIslandsTransparentChanged = onIslandsTransparentChanged;
        _onWindowsTransparentChanged = onWindowsTransparentChanged;
        _onSelfReminderChanged = onSelfReminderChanged;
        _onAutoStartChanged = onAutoStartChanged;
        _onOpenCommandTerminal = onOpenCommandTerminal;
        _onExitApp = onExitApp;
        _sound = sound;
        _prankService = prankService;
        _onResourceLimitChanged = onResourceLimitChanged;
        _onKeybindsChanged = onKeybindsChanged;
        _getFailedBindIds = getFailedBindIds;
        _getRemainingSelfReminderTime = getRemainingSelfReminderTime;
        _onFullUninstallRequested = onFullUninstallRequested;
        _onTriggerPrank = onTriggerPrank;
        _onPrankOptionsChanged = onPrankOptionsChanged;
        _onResetAllSettings = onResetAllSettings;
        _savedUsbSerial = currentUsbTriggerSerial;
        _savedUsbLabel = currentUsbTriggerLabel;
        _getRemovableDrives = getRemovableDrives;
        _onUsbTriggerSaved = onUsbTriggerSaved;
        _reminderCountdownTimer.Tick += (_, _) => UpdateReminderCountdownLabel();
        if (currentKeybinds != null)
        {
            _keybinds.AddRange(currentKeybinds.Select(b => new SettingKeybind
            {
                Id = b.Id,
                Setting = b.Setting,
                Modifiers = b.Modifiers,
                Key = b.Key
            }));
        }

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
        RefreshUsbDrivesList();
        UpdateUsbTriggerStatus();
        ResourceLimitCheckBox.IsChecked = currentResourceLimitEnabled;
        BindSettingComboBox.ItemsSource = AllBindableSettings.Select(KeybindFormatter.GetSettingLabel).ToArray();
        BindSettingComboBox.SelectedIndex = 0;
        RefreshKeybindsList();
        EffectsSelectedMonitorCheckBox.IsChecked = currentEffectsOnSelectedMonitorOnly;
        MusicIslandEnabledCheckBox.IsChecked = currentMusicIslandEnabled;
        MusicProviderComboBox.ItemsSource = MusicProviderLabels;
        int musicProviderIndex = Array.IndexOf(AllowedMusicProviders, currentMusicProvider);
        MusicProviderComboBox.SelectedIndex = musicProviderIndex >= 0 ? musicProviderIndex : 0;
        BatteryIslandEnabledCheckBox.IsChecked = currentBatteryIslandEnabled;
        BatteryThresholdComboBox.ItemsSource = AllowedBatteryThresholds.Select(t => $"{t}%").ToArray();
        int thresholdIndex = Array.IndexOf(AllowedBatteryThresholds, currentBatteryLowThreshold);
        BatteryThresholdComboBox.SelectedIndex = thresholdIndex >= 0 ? thresholdIndex : 2;
        BatteryThresholdComboBox.IsEnabled = currentBatteryIslandEnabled;
        IslandsTransparentCheckBox.IsChecked = currentIslandsTransparent;
        WindowsTransparentCheckBox.IsChecked = currentWindowsTransparent;
        int minRem = Math.Clamp(currentSelfReminderMinMinutes, 1, 120);
        int maxRem = Math.Clamp(currentSelfReminderMaxMinutes, minRem, 120);
        SelfReminderEnabledCheckBox.IsChecked = currentSelfReminderEnabled;
        SelfReminderMinSlider.Value = minRem;
        SelfReminderMaxSlider.Value = maxRem;
        SelfReminderMinLabel.Text = $"[{minRem} мин]";
        SelfReminderMaxLabel.Text = $"[{maxRem} мин]";
        SelfReminderMinSlider.IsEnabled = currentSelfReminderEnabled;
        SelfReminderMaxSlider.IsEnabled = currentSelfReminderEnabled;
        InitializeMicrophoneAndMonitorSelectors(currentMicrophone, currentMonitor);

        _lastScaleIndex = scaleIndex;
        _lastTimeoutIndex = timeoutIndex;
        _lastGlitchIndex = glitchIndex;
        _lastSoundPercent = volumePercent;
        _isInitialized = true;

        WindowAnimationHelper.AttachGlitchAnimations(
            this,
            WindowTranslate,
            WindowScale,
            _sound,
            canCloseImmediately: () => _isExiting);
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, RootContentGrid);
        Loaded += (_, _) => (SettingsTabControl.SelectedItem as UIElement)?.Focus();
        Closed += (_, _) => _reminderCountdownTimer.Stop();
        SyncReminderCountdownTimer();
        ApplyPrankOptionsToUi(currentPrankOptions ?? new PrankOptions());
        UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
        if (_prankService != null)
        {
            _prankService.TaskManagerStateChanged += OnTaskManagerStateChanged;
            Closed += (_, _) => _prankService.TaskManagerStateChanged -= OnTaskManagerStateChanged;
        }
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

    private void RefreshUsbDrivesButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        RefreshUsbDrivesList();
    }

    private void SaveUsbTriggerButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        int idx = UsbDriveComboBox.SelectedIndex;
        UsbDriveInfo? selectedDrive = idx >= 0 && idx < _usbDrives.Count ? _usbDrives[idx] : null;
        if (_onUsbTriggerSaved != null && !_onUsbTriggerSaved(selectedDrive))
        {
            return;
        }

        _savedUsbSerial = selectedDrive?.VolumeSerial;
        _savedUsbLabel = selectedDrive?.DisplayLabel;
        UpdateUsbTriggerStatus();
    }

    private void RefreshUsbDrivesList()
    {
        _usbDrives.Clear();
        var labels = new System.Collections.Generic.List<string>();

        _usbDrives.Add(null);
        labels.Add("[НЕ ВЫБРАНО — ОТКЛЮЧИТЬ]");

        var drives = _getRemovableDrives?.Invoke() ?? UsbTriggerService.EnumerateRemovableDrives();
        int selectedIndex = 0;

        foreach (UsbDriveInfo drive in drives)
        {
            _usbDrives.Add(drive);
            labels.Add(drive.DisplayLabel);
            if (!string.IsNullOrWhiteSpace(_savedUsbSerial) &&
                string.Equals(drive.VolumeSerial, _savedUsbSerial, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = _usbDrives.Count - 1;
            }
        }

        UsbDriveComboBox.ItemsSource = labels;
        UsbDriveComboBox.SelectedIndex = selectedIndex;
    }

    private void UpdateUsbTriggerStatus()
    {
        if (string.IsNullOrWhiteSpace(_savedUsbSerial))
        {
            UsbTriggerStatusText.Text = "[НЕ НАСТРОЕНО]";
            UsbTriggerStatusText.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#8fa8d6")!;
            return;
        }

        string display = string.IsNullOrWhiteSpace(_savedUsbLabel) ? $"[{_savedUsbSerial}]" : _savedUsbLabel;
        UsbTriggerStatusText.Text = $"[АКТИВНО: {display}]";
        UsbTriggerStatusText.Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#0fff55")!;
    }

    private const string TrelloBoardUrl = "https://trello.com/b/9HtHksWT/project-capricorn";
    private const string WebsiteUrl = "https://xterionsilker.github.io/ProjectCapricorn.github.io/";

    private void OpenTerminalButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _onOpenCommandTerminal?.Invoke();
    }

    private void OpenTrelloButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        OpenExternalUrl(TrelloBoardUrl, "Trello");
    }

    private void OpenWebsiteButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        OpenExternalUrl(WebsiteUrl, "сайт");
    }

    private void ResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        ResetSettingsBtn.Visibility = Visibility.Collapsed;
        ResetSettingsConfirmPanel.Visibility = Visibility.Visible;
    }

    private void CancelResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        ResetSettingsConfirmPanel.Visibility = Visibility.Collapsed;
        ResetSettingsBtn.Visibility = Visibility.Visible;
    }

    private void ConfirmResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        AppSettings resetSettings = _onResetAllSettings?.Invoke() ?? new AppSettings();
        ApplyAllSettingsToUi(resetSettings);
        ResetSettingsConfirmPanel.Visibility = Visibility.Collapsed;
        ResetSettingsBtn.Visibility = Visibility.Visible;
    }

    private void ApplyAllSettingsToUi(AppSettings settings)
    {
        _isInitialized = false;

        int scaleIndex = Array.IndexOf(AllowedScales, settings.ScalePercent);
        if (scaleIndex < 0) scaleIndex = 3;
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";
        _lastScaleIndex = scaleIndex;

        int timeoutIndex = Array.IndexOf(AllowedTimeouts, settings.IdleTimeoutSeconds);
        if (timeoutIndex < 0) timeoutIndex = 1;
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = $"[{AllowedTimeouts[timeoutIndex]} сек]";
        _lastTimeoutIndex = timeoutIndex;

        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, settings.ScreenGlitchLevel);
        if (glitchIndex < 0) glitchIndex = 0;
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";
        _lastGlitchIndex = glitchIndex;

        int speechIndex = Array.IndexOf(AllowedSpeechEngines, settings.SpeechEngine);
        SpeechEngineComboBox.SelectedIndex = speechIndex >= 0 ? speechIndex : 0;

        int volumePercent = (int)Math.Round(Math.Clamp(settings.SoundVolume, 0.0, 1.0) * 100);
        SoundVolumeSlider.Value = volumePercent;
        _lastSoundPercent = volumePercent;

        DiscordShowTrackCheckBox.IsChecked = settings.DiscordShowTrack;
        DiscordShowTimestampsCheckBox.IsChecked = settings.DiscordShowTimestamps;
        DiscordShowSpeechEngineCheckBox.IsChecked = settings.DiscordShowSpeechEngine;
        DiscordShowVersionCheckBox.IsChecked = settings.DiscordShowVersion;
        DiscordShowDownloadButtonCheckBox.IsChecked = settings.DiscordShowDownloadButton;
        DiscordShowAssetsCheckBox.IsChecked = settings.DiscordShowAssets;

        int musicProviderIndex = Array.IndexOf(AllowedMusicProviders, settings.MusicProvider);
        MusicProviderComboBox.SelectedIndex = musicProviderIndex >= 0 ? musicProviderIndex : 0;

        int thresholdIndex = Array.IndexOf(AllowedBatteryThresholds, settings.BatteryLowThresholdPercent);
        BatteryThresholdComboBox.SelectedIndex = thresholdIndex >= 0 ? thresholdIndex : 2;

        int minRem = Math.Clamp(settings.SelfReminderMinMinutes, 1, 120);
        int maxRem = Math.Clamp(settings.SelfReminderMaxMinutes, minRem, 120);
        SelfReminderMinSlider.Value = minRem;
        SelfReminderMaxSlider.Value = maxRem;
        SelfReminderMinLabel.Text = $"[{minRem} мин]";
        SelfReminderMaxLabel.Text = $"[{maxRem} мин]";

        AutoStartCheckBox.IsChecked = false;
        _savedUsbSerial = settings.UsbTriggerVolumeSerial;
        _savedUsbLabel = settings.UsbTriggerDriveLabel;
        RefreshUsbDrivesList();
        UpdateUsbTriggerStatus();

        _keybinds.Clear();
        RefreshKeybindsList();
        InitializeMicrophoneAndMonitorSelectors(settings.MicrophoneDeviceName, settings.SelectedMonitorDeviceName);

        SyncToggleStates(settings);
    }

    private void UninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        UninstallBtn.Visibility = Visibility.Collapsed;
        UninstallConfirmPanel.Visibility = Visibility.Visible;
    }

    private void CancelUninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        UninstallConfirmPanel.Visibility = Visibility.Collapsed;
        UninstallBtn.Visibility = Visibility.Visible;
    }

    private void ConfirmUninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.ShutdownPowerOff);
        _isExiting = true;
        _onFullUninstallRequested?.Invoke();
    }

    private void OpenExternalUrl(string url, string targetName)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            UpdateStatusText.Visibility = Visibility.Visible;
            UpdateStatusText.Text = $"Не удалось открыть {targetName}: {ex.Message}";
        }
    }

    private void InitializeMicrophoneAndMonitorSelectors(string? currentMicrophone, string? currentMonitor)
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

    private void MusicIslandEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onMusicIslandChanged?.Invoke(MusicIslandEnabledCheckBox.IsChecked == true);
    }

    private void MusicProviderComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int idx = MusicProviderComboBox.SelectedIndex;
        if (idx < 0 || idx >= AllowedMusicProviders.Length) return;
        _sound?.Play(SoundEffect.UiClick);
        _onMusicProviderChanged?.Invoke(AllowedMusicProviders[idx]);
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
        if (remaining is not { } span) return "[ожидание...]";
        if (span <= TimeSpan.Zero) return "[скоро]";
        int totalSeconds = (int)Math.Ceiling(span.TotalSeconds);
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;
        return hours > 0
            ? $"[через {hours:D2}:{minutes:D2}:{seconds:D2}]"
            : $"[через {minutes:D2}:{seconds:D2}]";
    }

    private void SettingsTabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized || !ReferenceEquals(e.OriginalSource, SettingsTabControl)) return;
        _sound?.Play(SoundEffect.TabSwitch);
        SyncReminderCountdownTimer();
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
        if (_isCapturingKeybind)
        {
            HandleKeybindCapture(e);
            return;
        }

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
        _isExiting = true;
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

    private void OnTaskManagerStateChanged(bool isDisabled)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        Dispatcher.BeginInvoke(() => UpdateTaskManagerStatus(isDisabled));
    }

    private void UpdateTaskManagerStatus(bool isDisabled)
    {
        TaskMgrStatusText.Text = isDisabled ? "[ЗАБЛОКИРОВАН]" : "[ДОСТУПЕН]";
        TaskMgrStatusText.Foreground = isDisabled
            ? new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#fe092b"))
            : new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#0fff55"));
        EnableTaskMgrBtn.IsEnabled = isDisabled;
        EnableTaskMgrBtn.Opacity = isDisabled ? 1.0 : 0.45;
    }

    private void EnableTaskMgrButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _prankService?.EnableTaskManager();
        UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
    }

    private void TriggerPrankButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string tag } ||
            !Enum.TryParse<CapriPrankType>(tag, out CapriPrankType prankType))
        {
            return;
        }

        bool started = _onTriggerPrank?.Invoke(prankType) == true;
        if (started)
        {
            _sound?.Play(SoundEffect.GlitchBurst);
            PrankTriggerStatusText.Text = $"[ACTIVE] Пранк запущен: {prankType}";
            PrankTriggerStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#0fff55"));
            UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
        }
        else
        {
            _sound?.Play(SoundEffect.CmdError);
            PrankTriggerStatusText.Text = $"[BUSY] Пранк {prankType} уже активен или недоступен";
            PrankTriggerStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#fe092b"));
        }
    }

    private void RestoreAllPranksButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _prankService?.RestoreAll();
        UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
        PrankTriggerStatusText.Text = "[RESTORED] Все активные пранки сброшены";
        PrankTriggerStatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#0fff55"));
    }

    private void PrankOptionsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdatePranksAvailability();
        _onPrankOptionsChanged?.Invoke(new PrankOptions(
            PranksEnabledCheckBox.IsChecked == true,
            PrankMouseInversionCheckBox.IsChecked == true,
            PrankScreenFlipCheckBox.IsChecked == true,
            PrankDisableTaskManagerCheckBox.IsChecked == true,
            PrankWinlockerCheckBox.IsChecked == true,
            PrankKeyboardLockCheckBox.IsChecked == true,
            PrankCrashSpotifyCheckBox.IsChecked == true,
            PrankCrashSteamCheckBox.IsChecked == true,
            PrankDisconnectInternetCheckBox.IsChecked == true,
            PrankMuteSoundCheckBox.IsChecked == true,
            PrankCrashDiscordCheckBox.IsChecked == true,
            PrankCrashBrowserCheckBox.IsChecked == true,
            PrankFakeSystemErrorsCheckBox.IsChecked == true,
            PrankMouseLockCheckBox.IsChecked == true,
            PrankBrowserSearchCheckBox.IsChecked == true,
            PrankKeyboardLayoutCheckBox.IsChecked == true));
    }

    private void ApplyPrankOptionsToUi(PrankOptions options)
    {
        PranksEnabledCheckBox.IsChecked = options.Enabled;
        PrankMouseInversionCheckBox.IsChecked = options.MouseInversionEnabled;
        PrankScreenFlipCheckBox.IsChecked = options.ScreenFlipEnabled;
        PrankDisableTaskManagerCheckBox.IsChecked = options.DisableTaskManagerEnabled;
        PrankWinlockerCheckBox.IsChecked = options.WinlockerEnabled;
        PrankKeyboardLockCheckBox.IsChecked = options.KeyboardLockEnabled;
        PrankCrashSpotifyCheckBox.IsChecked = options.CrashSpotifyEnabled;
        PrankCrashSteamCheckBox.IsChecked = options.CrashSteamEnabled;
        PrankDisconnectInternetCheckBox.IsChecked = options.DisconnectInternetEnabled;
        PrankMuteSoundCheckBox.IsChecked = options.MuteSoundEnabled;
        PrankCrashDiscordCheckBox.IsChecked = options.CrashDiscordEnabled;
        PrankCrashBrowserCheckBox.IsChecked = options.CrashBrowserEnabled;
        PrankFakeSystemErrorsCheckBox.IsChecked = options.FakeSystemErrorsEnabled;
        PrankMouseLockCheckBox.IsChecked = options.MouseLockEnabled;
        PrankBrowserSearchCheckBox.IsChecked = options.BrowserSearchEnabled;
        PrankKeyboardLayoutCheckBox.IsChecked = options.KeyboardLayoutEnabled;
        UpdatePranksAvailability();
    }

    private void UpdatePranksAvailability()
    {
        bool masterEnabled = PranksEnabledCheckBox.IsChecked == true;
        (System.Windows.Controls.CheckBox CheckBox, System.Windows.Controls.Button TriggerBtn)[] pairs =
        [
            (PrankMouseInversionCheckBox, TriggerMousePrankBtn),
            (PrankScreenFlipCheckBox, TriggerScreenFlipPrankBtn),
            (PrankDisableTaskManagerCheckBox, TriggerTaskMgrPrankBtn),
            (PrankWinlockerCheckBox, TriggerWinlockerPrankBtn),
            (PrankKeyboardLockCheckBox, TriggerKeyboardLockPrankBtn),
            (PrankCrashSpotifyCheckBox, TriggerCrashSpotifyPrankBtn),
            (PrankCrashSteamCheckBox, TriggerCrashSteamPrankBtn),
            (PrankDisconnectInternetCheckBox, TriggerDisconnectInternetPrankBtn),
            (PrankMuteSoundCheckBox, TriggerMuteSoundPrankBtn),
            (PrankCrashDiscordCheckBox, TriggerCrashDiscordPrankBtn),
            (PrankCrashBrowserCheckBox, TriggerCrashBrowserPrankBtn),
            (PrankFakeSystemErrorsCheckBox, TriggerFakeSystemErrorsPrankBtn),
            (PrankMouseLockCheckBox, TriggerMouseLockPrankBtn),
            (PrankBrowserSearchCheckBox, TriggerBrowserSearchPrankBtn),
            (PrankKeyboardLayoutCheckBox, TriggerKeyboardLayoutPrankBtn)
        ];

        foreach (var (checkBox, triggerBtn) in pairs)
        {
            checkBox.IsEnabled = masterEnabled;
            triggerBtn.IsEnabled = masterEnabled && checkBox.IsChecked == true;
        }
    }

    private void ResourceLimitCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onResourceLimitChanged?.Invoke(ResourceLimitCheckBox.IsChecked == true);
    }

    public void SyncToggleStates(AppSettings settings)
    {
        _isInitialized = false;
        SoundEnabledCheckBox.IsChecked = settings.SoundEnabled;
        int percent = (int)Math.Round(SoundVolumeSlider.Value);
        SoundVolumeLabel.Text = settings.SoundEnabled ? $"[{percent}%]" : "[MUTE]";
        DiscordRpcCheckBox.IsChecked = settings.DiscordRpcEnabled;
        UpdateDiscordElementsAvailability();
        MusicIslandEnabledCheckBox.IsChecked = settings.MusicIslandEnabled;
        BatteryIslandEnabledCheckBox.IsChecked = settings.BatteryIslandEnabled;
        BatteryThresholdComboBox.IsEnabled = settings.BatteryIslandEnabled;
        SelfReminderEnabledCheckBox.IsChecked = settings.SelfReminderEnabled;
        SelfReminderMinSlider.IsEnabled = settings.SelfReminderEnabled;
        SelfReminderMaxSlider.IsEnabled = settings.SelfReminderEnabled;
        IslandsTransparentCheckBox.IsChecked = settings.IslandsTransparent;
        WindowsTransparentCheckBox.IsChecked = settings.WindowsTransparent;
        EffectsSelectedMonitorCheckBox.IsChecked = settings.EffectsOnSelectedMonitorOnly;
        AutoUpdateCheckBox.IsChecked = settings.AutoCheckUpdates;
        ResourceLimitCheckBox.IsChecked = settings.ResourceLimitEnabled;
        ApplyPrankOptionsToUi(PrankOptions.FromSettings(settings));
        _isInitialized = true;
        SyncReminderCountdownTimer();
    }

    private void BindCaptureButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _isCapturingKeybind = !_isCapturingKeybind;
        BindStatusText.Visibility = Visibility.Collapsed;
        BindCaptureBtn.Content = _isCapturingKeybind
            ? "[НАЖМИТЕ КЛАВИШИ... (ESC ОТМЕНА)]"
            : (_capturedKey != Key.None ? $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]" : "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]");
    }

    private void HandleKeybindCapture(KeyEventArgs e)
    {
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            _isCapturingKeybind = false;
            BindCaptureBtn.Content = _capturedKey != Key.None ? $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]" : "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]";
            return;
        }
        if (GlobalHotkeyService.IsModifierOnlyKey(key)) return;

        _capturedModifiers = Keyboard.Modifiers;
        _capturedKey = key;
        _isCapturingKeybind = false;
        BindCaptureBtn.Content = $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]";
        _sound?.Play(SoundEffect.UiTick);
    }

    private void AddBindButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_capturedKey == Key.None)
        {
            BindStatusText.Text = "Сначала захватите клавишу или комбинацию клавиш.";
            BindStatusText.Visibility = Visibility.Visible;
            return;
        }

        int idx = BindSettingComboBox.SelectedIndex;
        BindableSetting setting = idx >= 0 && idx < AllBindableSettings.Length ? AllBindableSettings[idx] : BindableSetting.ResourceLimit;
        _keybinds.RemoveAll(b => b.Modifiers == _capturedModifiers && b.Key == _capturedKey);
        _keybinds.Add(new SettingKeybind { Setting = setting, Modifiers = _capturedModifiers, Key = _capturedKey });

        _capturedModifiers = ModifierKeys.None;
        _capturedKey = Key.None;
        BindCaptureBtn.Content = "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]";
        BindStatusText.Visibility = Visibility.Collapsed;
        SaveAndRefreshKeybinds();
    }

    private void DeleteBindButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button btn || btn.Tag is not Guid id) return;
        _sound?.Play(SoundEffect.UiClick);
        _keybinds.RemoveAll(b => b.Id == id);
        SaveAndRefreshKeybinds();
    }

    private void SaveAndRefreshKeybinds()
    {
        _onKeybindsChanged?.Invoke(_keybinds.Select(b => new SettingKeybind { Id = b.Id, Setting = b.Setting, Modifiers = b.Modifiers, Key = b.Key }).ToList());
        RefreshKeybindsList();
    }

    private void RefreshKeybindsList()
    {
        var failed = _getFailedBindIds?.Invoke();
        var items = _keybinds.Select(b =>
        {
            bool isFailed = failed != null && failed.Contains(b.Id);
            return new KeybindListItem(b.Id, KeybindFormatter.GetSettingLabel(b.Setting), KeybindFormatter.FormatHotkey(b.Modifiers, b.Key),
                isFailed ? "Конфликт: комбинация уже занята в системе" : "", isFailed ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();
        KeybindsList.ItemsSource = items;
        EmptyBindsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private sealed record KeybindListItem(Guid Id, string SettingLabel, string HotkeyText, string StatusNote, Visibility StatusVisibility);
}
