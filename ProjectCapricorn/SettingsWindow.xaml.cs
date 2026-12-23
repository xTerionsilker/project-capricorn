using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Input;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "_activeHelpWindow manages its own lifecycle via Closed.")]
public partial class SettingsWindow : Window
{
    public static readonly double[] AllowedScales = [25, 50, 75, 100, 125, 150, 200, 250];
    // 0 — бесконечный период: Капри не уходит по бездействию.
    public static readonly int[] AllowedTimeouts = [3, 5, 10, 0];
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
        SpeechRecognitionEngine.Sherpa,
        SpeechRecognitionEngine.GigaAM
    ];
    public static readonly string[] SpeechEngineLabels = ["SHERPA", "GIGAAM-V4"];
    public static readonly MusicProvider[] AllowedMusicProviders = [MusicProvider.Spotify];
    public static readonly string[] MusicProviderLabels = ["Spotify"];

    public static readonly int[] AllowedBatteryThresholds = [10, 15, 20, 30];
    private readonly Action<double> _onScaleChanged;
    private readonly Action<int> _onTimeoutChanged;
    private readonly Action<ScreenGlitchLevel> _onGlitchLevelChanged;
    private readonly Action<SpeechRecognitionEngine> _onSpeechEngineChanged;
    private readonly Action<bool, double> _onSoundSettingsChanged;
    private readonly Action<bool> _onDiscordRpcChanged;
    private readonly Action<DiscordPresenceOptions>? _onDiscordOptionsChanged;
    private readonly Action<bool>? _onAutoCheckUpdatesChanged;
    private readonly Action<bool>? _onAutoDownloadUpdatesChanged;
    private readonly Func<System.Threading.Tasks.Task<string>>? _onCheckUpdatesNow;
    private readonly Action<string?>? _onMicrophoneChanged;
    private readonly Action<double>? _onMicrophoneGainChanged;
    private readonly Action<string?>? _onMonitorChanged;
    private readonly Action<bool>? _onEffectsOnSelectedMonitorOnlyChanged;
    private readonly Action<bool>? _onMusicIslandChanged;
    private readonly Action<MusicProvider>? _onMusicProviderChanged;
    private readonly Action<bool, int>? _onBatteryIslandChanged;
    private readonly Action<IslandAnchors>? _onIslandAnchorsChanged;
    private readonly Action<bool>? _onFocusModeChanged;
    private readonly Action<bool>? _onPerformanceIslandChanged;
    private readonly Action<bool, int, int>? _onSelfReminderChanged;
    private readonly Func<bool, bool>? _onAutoStartChanged;
    private readonly Func<System.Collections.Generic.IReadOnlyList<UsbDriveInfo>>? _getRemovableDrives;
    private readonly Func<UsbDriveInfo?, bool>? _onUsbTriggerSaved;
    private readonly Action? _onOpenCommandTerminal;
    private readonly Action? _onExitApp;
    private readonly Action<bool>? _onResourceLimitChanged;
    private readonly Action<bool>? _onVoiceFuzzyMatchingChanged;
    private readonly Action<System.Collections.Generic.List<SettingKeybind>>? _onKeybindsChanged;
    private readonly Action<System.Collections.Generic.List<LaunchPreset>>? _onLaunchPresetsChanged;
    private readonly Func<System.Collections.Generic.IReadOnlyCollection<Guid>>? _getFailedBindIds;
    private readonly Func<TimeSpan?>? _getRemainingSelfReminderTime;
    private readonly Action? _onFullUninstallRequested;
    private readonly System.Windows.Threading.DispatcherTimer _reminderCountdownTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private string _lastCountdownText = string.Empty;
    private readonly System.Collections.Generic.List<SettingKeybind> _keybinds = [];
    private readonly System.Collections.Generic.List<LaunchPreset> _launchPresets = [];
    private static readonly BindableSetting[] AllBindableSettings = Enum.GetValues<BindableSetting>();
    private bool _isCapturingKeybind;
    private ModifierKeys _capturedModifiers;
    private Key _capturedKey;
    private readonly ISoundPlayer? _sound;
    private readonly IUpdateService _updateService;
    private readonly IExternalUrlOpenerService _urlOpener;
    private readonly IDefenderExclusionService _defenderExclusion;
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
    private int _lastMicGainPercent;
    private readonly MicrophoneMonitorService _micMonitor = new();
    private bool _isInitialized;
    private bool _isExiting;
    private Views.HelpWindow? _activeHelpWindow;

    public SettingsWindow(SettingsWindowRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        InitializeComponent();
        VersionRun.Text = $" [{App.AppVersion}]";
        _onScaleChanged = r.OnScaleChanged;
        _onTimeoutChanged = r.OnTimeoutChanged;
        _onGlitchLevelChanged = r.OnGlitchLevelChanged;
        _onSpeechEngineChanged = r.OnSpeechEngineChanged;
        _onSoundSettingsChanged = r.OnSoundSettingsChanged;
        _onDiscordRpcChanged = r.OnDiscordRpcChanged;
        _onDiscordOptionsChanged = r.OnDiscordOptionsChanged;
        _onAutoCheckUpdatesChanged = r.OnAutoCheckUpdatesChanged;
        _onAutoDownloadUpdatesChanged = r.OnAutoDownloadUpdatesChanged;
        _onCheckUpdatesNow = r.OnCheckUpdatesManual;
        _onMicrophoneChanged = r.OnMicrophoneChanged;
        _onMicrophoneGainChanged = r.OnMicrophoneGainChanged;
        _onMonitorChanged = r.OnMonitorChanged;
        _onEffectsOnSelectedMonitorOnlyChanged = r.OnEffectsOnSelectedMonitorOnlyChanged;
        _onMusicIslandChanged = r.OnMusicIslandChanged;
        _onMusicProviderChanged = r.OnMusicProviderChanged;
        _onBatteryIslandChanged = r.OnBatteryIslandChanged;
        _onIslandAnchorsChanged = r.OnIslandAnchorsChanged;
        _onFocusModeChanged = r.OnFocusModeChanged;
        _onPerformanceIslandChanged = r.OnPerformanceIslandChanged;
        _onSelfReminderChanged = r.OnSelfReminderChanged;
        _onAutoStartChanged = r.OnAutoStartChanged;
        _onOpenCommandTerminal = r.OnOpenCommandTerminal;
        _onExitApp = r.OnShutdownApp;
        _sound = r.SoundService;
        _updateService = r.UpdateService;
        _urlOpener = r.UrlOpener;
        _defenderExclusion = r.DefenderExclusion;
        _reminders = r.Reminders;
        _calendar = r.Calendar;
        DefenderFolderText.Text = $"Папка приложения: {_defenderExclusion.AppFolderPath}";
        _onResourceLimitChanged = r.OnResourceLimitChanged;
        _onVoiceFuzzyMatchingChanged = r.OnVoiceFuzzyMatchingChanged;
        _onKeybindsChanged = r.OnKeybindsChanged;
        _onLaunchPresetsChanged = r.OnLaunchPresetsChanged;
        _getFailedBindIds = r.GetFailedBindIds;
        _getRemainingSelfReminderTime = r.GetRemainingSelfReminderTime;
        _onFullUninstallRequested = r.OnPerformFullUninstall;
        _onResetAllSettings = r.OnResetAllSettings;
        _savedUsbSerial = r.UsbTriggerVolumeSerial;
        _savedUsbLabel = r.UsbTriggerDriveLabel;
        _getRemovableDrives = r.GetRemovableDrives;
        _onUsbTriggerSaved = r.OnUsbTriggerSaved;
        _reminderCountdownTimer.Tick += (_, _) => UpdateReminderCountdownLabel();
        if (r.Keybinds != null)
        {
            _keybinds.AddRange(r.Keybinds.Select(b => new SettingKeybind
            {
                Id = b.Id,
                Setting = b.Setting,
                Modifiers = b.Modifiers,
                Key = b.Key
            }));
        }
        if (r.LaunchPresets != null)
        {
            _launchPresets.AddRange(CloneLaunchPresets(r.LaunchPresets));
        }

        ScaleSlider.Maximum = AllowedScales.Length - 1;
        int scaleIndex = Array.IndexOf(AllowedScales, r.ScalePercent);
        if (scaleIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.ScalePercent), r.ScalePercent, "Неизвестный масштаб персонажа.");
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";

        TimeoutSlider.Maximum = AllowedTimeouts.Length - 1;
        int timeoutIndex = Array.IndexOf(AllowedTimeouts, r.IdleTimeoutSeconds);
        if (timeoutIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.IdleTimeoutSeconds), r.IdleTimeoutSeconds, "Неизвестный таймер бездействия.");
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = FormatTimeoutLabel(AllowedTimeouts[timeoutIndex]);

        GlitchSlider.Maximum = AllowedGlitchLevels.Length - 1;
        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, r.GlitchLevel);
        if (glitchIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.GlitchLevel), r.GlitchLevel, "Неизвестный уровень глитчей.");
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";

        SpeechEngineComboBox.ItemsSource = SpeechEngineLabels;
        int speechIndex = Array.IndexOf(AllowedSpeechEngines, r.SpeechEngine);
        if (speechIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.SpeechEngine), r.SpeechEngine, "Неизвестный движок распознавания речи.");
        SpeechEngineComboBox.SelectedIndex = speechIndex;

        SoundEnabledCheckBox.IsChecked = r.SoundEnabled;
        VoiceFuzzyCheckBox.IsChecked = r.VoiceFuzzyMatchingEnabled;
        int volumePercent = (int)Math.Round(Math.Clamp(r.SoundVolume, 0.0, 1.0) * 100);
        SoundVolumeSlider.Value = volumePercent;
        SoundVolumeLabel.Text = r.SoundEnabled ? $"[{volumePercent}%]" : "[MUTE]";
        int micGainPercent = (int)Math.Round(SpeechAudioPipeline.ClampMicrophoneGain(r.MicrophoneGain) * 100);
        MicrophoneGainSlider.Value = micGainPercent;
        MicrophoneGainLabel.Text = $"[{micGainPercent}%]";
        DiscordRpcCheckBox.IsChecked = r.DiscordRpcEnabled;
        var discordOptions = r.DiscordOptions;
        DiscordShowTrackCheckBox.IsChecked = discordOptions.ShowTrack;
        DiscordShowTimestampsCheckBox.IsChecked = discordOptions.ShowTimestamps;
        DiscordShowSpeechEngineCheckBox.IsChecked = discordOptions.ShowSpeechEngine;
        DiscordShowVersionCheckBox.IsChecked = discordOptions.ShowVersion;
        DiscordShowDownloadButtonCheckBox.IsChecked = discordOptions.ShowDownloadButton;
        DiscordShowAssetsCheckBox.IsChecked = discordOptions.ShowAssets;
        UpdateDiscordElementsAvailability();
        AutoUpdateCheckBox.IsChecked = r.AutoCheckUpdates;
        AutoDownloadUpdatesCheckBox.IsChecked = r.AutoDownloadUpdates;
        UpdateAutoDownloadAvailability();
        _ = LoadAutoStartAsync(r.GetAutoStartEnabled);
        _ = RefreshUsbDrivesListAsync();
        UpdateUsbTriggerStatus();
        ResourceLimitCheckBox.IsChecked = r.ResourceLimitEnabled;
        BindSettingComboBox.ItemsSource = AllBindableSettings.Select(KeybindFormatter.GetSettingLabel).ToArray();
        BindSettingComboBox.SelectedIndex = 0;
        RefreshKeybindsList();
        RefreshLaunchPresetsList();
        InitializePlannerTab();
        EffectsSelectedMonitorCheckBox.IsChecked = r.EffectsOnSelectedMonitorOnly;
        MusicIslandEnabledCheckBox.IsChecked = r.MusicIslandEnabled;
        MusicProviderComboBox.ItemsSource = MusicProviderLabels;
        int musicProviderIndex = Array.IndexOf(AllowedMusicProviders, r.MusicProvider);
        if (musicProviderIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.MusicProvider), r.MusicProvider, "Неизвестный музыкальный провайдер.");
        MusicProviderComboBox.SelectedIndex = musicProviderIndex;
        BatteryIslandEnabledCheckBox.IsChecked = r.BatteryIslandEnabled;
        BatteryThresholdComboBox.ItemsSource = AllowedBatteryThresholds.Select(t => $"{t}%").ToArray();
        int thresholdIndex = Array.IndexOf(AllowedBatteryThresholds, r.BatteryLowThresholdPercent);
        if (thresholdIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(r.BatteryLowThresholdPercent), r.BatteryLowThresholdPercent, "Неизвестный порог заряда батареи.");
        BatteryThresholdComboBox.SelectedIndex = thresholdIndex;
        BatteryThresholdComboBox.IsEnabled = r.BatteryIslandEnabled;
        PerformanceIslandEnabledCheckBox.IsChecked = r.PerformanceIslandEnabled;
        string[] anchorLabels = IslandAnchorInfo.All.Select(IslandAnchorInfo.GetLabel).ToArray();
        MusicAnchorComboBox.ItemsSource = anchorLabels;
        BatteryAnchorComboBox.ItemsSource = anchorLabels;
        PerformanceAnchorComboBox.ItemsSource = anchorLabels;
        MusicAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Music);
        BatteryAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Battery);
        PerformanceAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Performance);
        FocusModeEnabledCheckBox.IsChecked = r.FocusModeEnabled;
        int minRem = Math.Clamp(r.SelfReminderMinMinutes, 1, 120);
        int maxRem = Math.Clamp(r.SelfReminderMaxMinutes, minRem, 120);
        SelfReminderEnabledCheckBox.IsChecked = r.SelfReminderEnabled;
        SelfReminderMinSlider.Value = minRem;
        SelfReminderMaxSlider.Value = maxRem;
        SelfReminderMinLabel.Text = $"[{minRem} мин]";
        SelfReminderMaxLabel.Text = $"[{maxRem} мин]";
        SelfReminderMinSlider.IsEnabled = r.SelfReminderEnabled;
        SelfReminderMaxSlider.IsEnabled = r.SelfReminderEnabled;
        InitializeMicrophoneSelector(r.MicrophoneDeviceName);
        InitializeMonitorSelector(r.SelectedMonitorDeviceName);

        _lastScaleIndex = scaleIndex;
        _lastTimeoutIndex = timeoutIndex;
        _lastGlitchIndex = glitchIndex;
        _lastSoundPercent = volumePercent;
        _lastMicGainPercent = micGainPercent;
        if (r.InitialTabIndex >= 0 && r.InitialTabIndex < SettingsTabControl.Items.Count)
        {
            SettingsTabControl.SelectedIndex = r.InitialTabIndex;
        }

        _isInitialized = true;

        _micMonitor.LevelChanged += OnMicrophoneMonitorLevelChanged;

        AttachPresetCloseGuard();
        WindowAnimationHelper.AttachGlitchAnimations(
            this,
            WindowTranslate,
            WindowScale,
            _sound,
            canCloseImmediately: () => _isExiting);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, RootContentGrid);
        Loaded += (_, _) => (SettingsTabControl.SelectedItem as UIElement)?.Focus();
        Closed += (_, _) =>
        {
            _usbQueryVersion++;
            _autoStartQueryVersion++;
            _reminderCountdownTimer.Stop();
            if (_reminders is not null) _reminders.Changed -= OnPlannerServiceChanged;
            if (_calendar is not null) _calendar.Changed -= OnPlannerServiceChanged;
            _micMonitor.LevelChanged -= OnMicrophoneMonitorLevelChanged;
            _micMonitor.Dispose();
        };
        SyncReminderCountdownTimer();
    }

    private void ApplyAllSettingsToUi(AppSettings settings)
    {
        _isInitialized = false;

        int scaleIndex = Array.IndexOf(AllowedScales, settings.ScalePercent);
        if (scaleIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.ScalePercent), settings.ScalePercent, "Неизвестный масштаб персонажа.");
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";
        _lastScaleIndex = scaleIndex;

        int timeoutIndex = Array.IndexOf(AllowedTimeouts, settings.IdleTimeoutSeconds);
        if (timeoutIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.IdleTimeoutSeconds), settings.IdleTimeoutSeconds, "Неизвестный таймер бездействия.");
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = FormatTimeoutLabel(AllowedTimeouts[timeoutIndex]);
        _lastTimeoutIndex = timeoutIndex;

        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, settings.ScreenGlitchLevel);
        if (glitchIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.ScreenGlitchLevel), settings.ScreenGlitchLevel, "Неизвестный уровень глитчей.");
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";
        _lastGlitchIndex = glitchIndex;

        int speechIndex = Array.IndexOf(AllowedSpeechEngines, settings.SpeechEngine);
        if (speechIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.SpeechEngine), settings.SpeechEngine, "Неизвестный движок распознавания речи.");
        SpeechEngineComboBox.SelectedIndex = speechIndex;

        int volumePercent = (int)Math.Round(Math.Clamp(settings.SoundVolume, 0.0, 1.0) * 100);
        SoundVolumeSlider.Value = volumePercent;
        _lastSoundPercent = volumePercent;

        int micGainPercent = (int)Math.Round(SpeechAudioPipeline.ClampMicrophoneGain(settings.MicrophoneGain) * 100);
        MicrophoneGainSlider.Value = micGainPercent;
        MicrophoneGainLabel.Text = $"[{micGainPercent}%]";
        _lastMicGainPercent = micGainPercent;
        StopMicrophoneTest();

        DiscordShowTrackCheckBox.IsChecked = settings.DiscordShowTrack;
        DiscordShowTimestampsCheckBox.IsChecked = settings.DiscordShowTimestamps;
        DiscordShowSpeechEngineCheckBox.IsChecked = settings.DiscordShowSpeechEngine;
        DiscordShowVersionCheckBox.IsChecked = settings.DiscordShowVersion;
        DiscordShowDownloadButtonCheckBox.IsChecked = settings.DiscordShowDownloadButton;
        DiscordShowAssetsCheckBox.IsChecked = settings.DiscordShowAssets;

        int musicProviderIndex = Array.IndexOf(AllowedMusicProviders, settings.MusicProvider);
        if (musicProviderIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.MusicProvider), settings.MusicProvider, "Неизвестный музыкальный провайдер.");
        MusicProviderComboBox.SelectedIndex = musicProviderIndex;

        int thresholdIndex = Array.IndexOf(AllowedBatteryThresholds, settings.BatteryLowThresholdPercent);
        if (thresholdIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(settings.BatteryLowThresholdPercent), settings.BatteryLowThresholdPercent, "Неизвестный порог заряда батареи.");
        BatteryThresholdComboBox.SelectedIndex = thresholdIndex;

        int minRem = Math.Clamp(settings.SelfReminderMinMinutes, 1, 120);
        int maxRem = Math.Clamp(settings.SelfReminderMaxMinutes, minRem, 120);
        SelfReminderMinSlider.Value = minRem;
        SelfReminderMaxSlider.Value = maxRem;
        SelfReminderMinLabel.Text = $"[{minRem} мин]";
        SelfReminderMaxLabel.Text = $"[{maxRem} мин]";

        _autoStartQueryVersion++;
        AutoStartCheckBox.IsEnabled = true;
        AutoStartCheckBox.IsChecked = false;
        _savedUsbSerial = settings.UsbTriggerVolumeSerial;
        _savedUsbLabel = settings.UsbTriggerDriveLabel;
        _ = RefreshUsbDrivesListAsync();
        UpdateUsbTriggerStatus();

        _keybinds.Clear();
        if (settings.Keybinds != null)
        {
            _keybinds.AddRange(settings.Keybinds.Select(b => new SettingKeybind
            {
                Id = b.Id,
                Setting = b.Setting,
                Modifiers = b.Modifiers,
                Key = b.Key
            }));
        }
        RefreshKeybindsList();

        _launchPresets.Clear();
        if (settings.LaunchPresets != null)
        {
            _launchPresets.AddRange(CloneLaunchPresets(settings.LaunchPresets));
        }
        _selectedPresetIndex = -1;
        PresetNameTextBox.Text = string.Empty;
        PresetAppsTextBox.Text = string.Empty;
        PresetStatusText.Visibility = Visibility.Collapsed;
        RefreshLaunchPresetsList();

        InitializeMicrophoneSelector(settings.MicrophoneDeviceName);
        InitializeMonitorSelector(settings.SelectedMonitorDeviceName);

        SyncToggleStates(settings);
    }

    private void SettingsTabControl_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized || !ReferenceEquals(e.OriginalSource, SettingsTabControl)) return;
        _sound?.Play(SoundEffect.TabSwitch);
        if (SettingsTabControl.SelectedContent is UIElement content)
        {
            WindowAnimationHelper.PlayContentEnter(content);
        }
        SyncReminderCountdownTimer();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        RequestWindowClose();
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

        _activeHelpWindow = new Views.HelpWindow(_sound, _updateService, _urlOpener);
        _activeHelpWindow.Closed += (_, _) => _activeHelpWindow = null;
        _activeHelpWindow.Show();
        _activeHelpWindow.Activate();
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e)
    {
        RequestExitApp();
    }

    public void SyncToggleStates(AppSettings settings)
    {
        _isInitialized = false;
        SoundEnabledCheckBox.IsChecked = settings.SoundEnabled;
        VoiceFuzzyCheckBox.IsChecked = settings.VoiceFuzzyMatchingEnabled;
        int percent = (int)Math.Round(SoundVolumeSlider.Value);
        SoundVolumeLabel.Text = settings.SoundEnabled ? $"[{percent}%]" : "[MUTE]";
        DiscordRpcCheckBox.IsChecked = settings.DiscordRpcEnabled;
        UpdateDiscordElementsAvailability();
        MusicIslandEnabledCheckBox.IsChecked = settings.MusicIslandEnabled;
        BatteryIslandEnabledCheckBox.IsChecked = settings.BatteryIslandEnabled;
        BatteryThresholdComboBox.IsEnabled = settings.BatteryIslandEnabled;
        PerformanceIslandEnabledCheckBox.IsChecked = settings.PerformanceIslandEnabled;
        MusicAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.MusicIslandAnchor);
        BatteryAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.BatteryIslandAnchor);
        PerformanceAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.PerformanceIslandAnchor);
        FocusModeEnabledCheckBox.IsChecked = settings.FocusModeEnabled;
        SelfReminderEnabledCheckBox.IsChecked = settings.SelfReminderEnabled;
        SelfReminderMinSlider.IsEnabled = settings.SelfReminderEnabled;
        SelfReminderMaxSlider.IsEnabled = settings.SelfReminderEnabled;
        EffectsSelectedMonitorCheckBox.IsChecked = settings.EffectsOnSelectedMonitorOnly;
        AutoUpdateCheckBox.IsChecked = settings.AutoCheckUpdates;
        AutoDownloadUpdatesCheckBox.IsChecked = settings.AutoDownloadUpdates;
        UpdateAutoDownloadAvailability();
        ResourceLimitCheckBox.IsChecked = settings.ResourceLimitEnabled;
        _isInitialized = true;
        SyncReminderCountdownTimer();
        RefreshPlannerLists();
    }
}
