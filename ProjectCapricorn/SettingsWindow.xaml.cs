using System;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

internal sealed record ModPackViewModel(
    ModPackInfo Pack, string DisplayLine, string DetailsLine, Brush StatusColor, ImageSource? Preview);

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
    private readonly Action<bool>? _onIslandsTransparentChanged;
    private readonly Action<bool>? _onWindowsTransparentChanged;
    private readonly Action<bool>? _onFocusModeChanged;
    private readonly Action<bool>? _onPerformanceIslandChanged;
    private readonly Action<bool>? _onTtsChanged;
    private readonly Action<string?>? _onTtsVoiceChanged;
    private readonly Action<int>? _onTtsRateChanged;
    private readonly System.Collections.Generic.List<string?> _ttsVoiceIds = [];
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
    private int _lastMicGainPercent;
    private readonly MicrophoneMonitorService _micMonitor = new();
    private bool _isInitialized;
    private bool _isExiting;
    private Views.HelpWindow? _activeHelpWindow;
    private ModCatalog _modCatalog = ModCatalog.Empty;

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
        _onIslandsTransparentChanged = r.OnIslandsTransparentChanged;
        _onWindowsTransparentChanged = r.OnWindowsTransparentChanged;
        _onFocusModeChanged = r.OnFocusModeChanged;
        _onPerformanceIslandChanged = r.OnPerformanceIslandChanged;
        _onTtsChanged = r.OnTtsChanged;
        _onTtsVoiceChanged = r.OnTtsVoiceChanged;
        _onTtsRateChanged = r.OnTtsRateChanged;
        _onSelfReminderChanged = r.OnSelfReminderChanged;
        _onAutoStartChanged = r.OnAutoStartChanged;
        _onOpenCommandTerminal = r.OnOpenCommandTerminal;
        _onExitApp = r.OnShutdownApp;
        _sound = r.SoundService;
        _prankService = r.PrankService;
        _onResourceLimitChanged = r.OnResourceLimitChanged;
        _onKeybindsChanged = r.OnKeybindsChanged;
        _getFailedBindIds = r.GetFailedBindIds;
        _getRemainingSelfReminderTime = r.GetRemainingSelfReminderTime;
        _onFullUninstallRequested = r.OnPerformFullUninstall;
        _onTriggerPrank = r.OnTriggerManualPrank;
        _onPrankOptionsChanged = r.OnPrankOptionsChanged;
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

        ScaleSlider.Maximum = AllowedScales.Length - 1;
        int scaleIndex = Array.IndexOf(AllowedScales, r.ScalePercent);
        if (scaleIndex < 0) scaleIndex = 3;
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";

        TimeoutSlider.Maximum = AllowedTimeouts.Length - 1;
        int timeoutIndex = Array.IndexOf(AllowedTimeouts, r.IdleTimeoutSeconds);
        if (timeoutIndex < 0) timeoutIndex = 1;
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = $"[{AllowedTimeouts[timeoutIndex]} сек]";

        GlitchSlider.Maximum = AllowedGlitchLevels.Length - 1;
        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, r.GlitchLevel);
        if (glitchIndex < 0) glitchIndex = 0;
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";

        SpeechEngineComboBox.ItemsSource = SpeechEngineLabels;
        int speechIndex = Array.IndexOf(AllowedSpeechEngines, r.SpeechEngine);
        SpeechEngineComboBox.SelectedIndex = speechIndex >= 0 ? speechIndex : 0;

        SoundEnabledCheckBox.IsChecked = r.SoundEnabled;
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
        AutoStartCheckBox.IsChecked = r.AutoStartEnabled;
        RefreshUsbDrivesList();
        UpdateUsbTriggerStatus();
        ResourceLimitCheckBox.IsChecked = r.ResourceLimitEnabled;
        BindSettingComboBox.ItemsSource = AllBindableSettings.Select(KeybindFormatter.GetSettingLabel).ToArray();
        BindSettingComboBox.SelectedIndex = 0;
        RefreshKeybindsList();
        EffectsSelectedMonitorCheckBox.IsChecked = r.EffectsOnSelectedMonitorOnly;
        MusicIslandEnabledCheckBox.IsChecked = r.MusicIslandEnabled;
        MusicProviderComboBox.ItemsSource = MusicProviderLabels;
        int musicProviderIndex = Array.IndexOf(AllowedMusicProviders, r.MusicProvider);
        MusicProviderComboBox.SelectedIndex = musicProviderIndex >= 0 ? musicProviderIndex : 0;
        BatteryIslandEnabledCheckBox.IsChecked = r.BatteryIslandEnabled;
        BatteryThresholdComboBox.ItemsSource = AllowedBatteryThresholds.Select(t => $"{t}%").ToArray();
        int thresholdIndex = Array.IndexOf(AllowedBatteryThresholds, r.BatteryLowThresholdPercent);
        BatteryThresholdComboBox.SelectedIndex = thresholdIndex >= 0 ? thresholdIndex : 2;
        BatteryThresholdComboBox.IsEnabled = r.BatteryIslandEnabled;
        PerformanceIslandEnabledCheckBox.IsChecked = r.PerformanceIslandEnabled;
        string[] anchorLabels = IslandAnchorInfo.All.Select(IslandAnchorInfo.GetLabel).ToArray();
        MusicAnchorComboBox.ItemsSource = anchorLabels;
        BatteryAnchorComboBox.ItemsSource = anchorLabels;
        PerformanceAnchorComboBox.ItemsSource = anchorLabels;
        MusicAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Music);
        BatteryAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Battery);
        PerformanceAnchorComboBox.SelectedIndex = GetAnchorIndex(r.IslandAnchors.Performance);
        TtsEnabledCheckBox.IsChecked = r.TtsEnabled;
        _ttsVoiceIds.AddRange(r.TtsVoices.Select(voice => (string?)voice.Id));
        TtsVoiceComboBox.ItemsSource = r.TtsVoices.Select(voice => voice.Name).ToArray();
        int ttsIndex = _ttsVoiceIds.IndexOf(r.TtsVoiceId ?? _ttsVoiceIds.FirstOrDefault());
        TtsVoiceComboBox.SelectedIndex = ttsIndex >= 0 ? ttsIndex : 0;
        TtsVoiceComboBox.IsEnabled = r.TtsEnabled;
        int ttsRate = Math.Clamp(r.TtsRatePercent, 80, 200);
        TtsRateSlider.Value = ttsRate;
        TtsRateLabel.Text = $"[{ttsRate}%]";
        TtsRateSlider.IsEnabled = r.TtsEnabled;
        IslandsTransparentCheckBox.IsChecked = r.IslandsTransparent;
        WindowsTransparentCheckBox.IsChecked = r.WindowsTransparent;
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
        InitializeMicrophoneAndMonitorSelectors(r.MicrophoneDeviceName, r.SelectedMonitorDeviceName);
        ModsPathTextBlock.Text = $"Путь: {ModAssetService.DefaultPacksFolder}";
        RefreshModPacks();

        _lastScaleIndex = scaleIndex;
        _lastTimeoutIndex = timeoutIndex;
        _lastGlitchIndex = glitchIndex;
        _lastSoundPercent = volumePercent;
        _lastMicGainPercent = micGainPercent;
        _isInitialized = true;

        _micMonitor.LevelChanged += OnMicrophoneMonitorLevelChanged;

        WindowAnimationHelper.AttachGlitchAnimations(
            this,
            WindowTranslate,
            WindowScale,
            _sound,
            canCloseImmediately: () => _isExiting);
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, RootContentGrid);
        Loaded += (_, _) => (SettingsTabControl.SelectedItem as UIElement)?.Focus();
        Closed += (_, _) =>
        {
            _reminderCountdownTimer.Stop();
            _micMonitor.LevelChanged -= OnMicrophoneMonitorLevelChanged;
            _micMonitor.Dispose();
        };
        SyncReminderCountdownTimer();
        ApplyPrankOptionsToUi(r.PrankOptions);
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
        UpdateAutoDownloadAvailability();
    }

    private void AutoDownloadUpdatesCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onAutoDownloadUpdatesChanged?.Invoke(AutoDownloadUpdatesCheckBox.IsChecked == true);
    }

    private void UpdateAutoDownloadAvailability()
    {
        bool autoCheckEnabled = AutoUpdateCheckBox.IsChecked == true;
        AutoDownloadUpdatesCheckBox.IsEnabled = autoCheckEnabled;
        AutoDownloadHint.Text = autoCheckEnabled
            ? "Скачает и перезапустится без окна-предложения"
            : "Доступно при включённом автообновлении";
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
            UsbTriggerStatusText.Foreground = CapriPalette.MutedBlue;
            return;
        }

        string display = string.IsNullOrWhiteSpace(_savedUsbLabel) ? $"[{_savedUsbSerial}]" : _savedUsbLabel;
        UsbTriggerStatusText.Text = $"[АКТИВНО: {display}]";
        UsbTriggerStatusText.Foreground = CapriPalette.NeonGreen;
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
            string? selectedMic = _microphoneNames[idx];
            _onMicrophoneChanged?.Invoke(selectedMic);
            if (_micMonitor.IsRunning)
            {
                StartMicrophoneTest(selectedMic);
            }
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
        return index >= 0 ? index : all.ToList().IndexOf(IslandAnchor.TopRight);
    }

    private void FocusModeEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onFocusModeChanged?.Invoke(FocusModeEnabledCheckBox.IsChecked == true);
    }

    private void TtsEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        bool enabled = TtsEnabledCheckBox.IsChecked == true;
        TtsVoiceComboBox.IsEnabled = enabled;
        TtsRateSlider.IsEnabled = enabled;
        _onTtsChanged?.Invoke(enabled);
    }

    private void TtsVoiceComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int index = TtsVoiceComboBox.SelectedIndex;
        if (index < 0 || index >= _ttsVoiceIds.Count) return;
        _sound?.Play(SoundEffect.UiClick);
        _onTtsVoiceChanged?.Invoke(_ttsVoiceIds[index]);
    }

    private void TtsRateSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int rate = (int)Math.Round(e.NewValue);
        TtsRateLabel.Text = $"[{rate}%]";
        _onTtsRateChanged?.Invoke(rate);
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

    private static string ModStatusLabel(ModPackStatus status) => status switch
    {
        ModPackStatus.Compatible => "OK",
        ModPackStatus.Disabled => "OFF",
        ModPackStatus.IncompatibleVersion => "VER",
        ModPackStatus.MissingDependency => "DEP",
        ModPackStatus.CircularDependency => "CYC",
        _ => "ERR"
    };

    private static Brush ModStatusBrush(ModPackStatus status)
    {
        string color = status switch
        {
            ModPackStatus.Compatible => "#0fff55",
            ModPackStatus.Disabled => "#f0f1f5",
            _ => "#fe092b"
        };
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private void RefreshModPacks()
    {
        _modCatalog = ModAssetService.LoadCatalog();
        var items = _modCatalog.Packs
            .OrderBy(p => p.LoadOrder)
            .Select(pack =>
            {
                string details = string.IsNullOrWhiteSpace(pack.Manifest.Description)
                    ? string.Join(" · ", pack.Issues)
                    : pack.Manifest.Description + (pack.Issues.Count > 0
                        ? " · " + string.Join(" · ", pack.Issues) : string.Empty);

                ImageSource? preview = null;
                string? previewPath = pack.Manifest.Preview;
                if (!string.IsNullOrWhiteSpace(previewPath)
                    && ModManifestValidator.IsSafeRelativePath(previewPath))
                {
                    string fullPath = Path.Combine(pack.FolderPath,
                        previewPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(fullPath))
                    {
                        try
                        {
                            var image = new BitmapImage();
                            image.BeginInit();
                            image.CacheOption = BitmapCacheOption.OnLoad;
                            image.UriSource = new Uri(fullPath);
                            image.EndInit();
                            preview = image;
                        }
                        catch { }
                    }
                }

                return new ModPackViewModel(pack,
                    $"[{ModStatusLabel(pack.Status)}] {pack.DisplayName} v{pack.Manifest.Version} — {pack.Manifest.Author}",
                    details, ModStatusBrush(pack.Status), preview);
            })
            .ToList();

        ModPacksList.ItemsSource = items;
        ModPackStatusTextBlock.Text =
            $"ПАКОВ: {items.Count} · АКТИВНЫХ: {_modCatalog.Packs.Count(p => p.IsActive)}"
            + (_modCatalog.Errors.Count > 0 ? $" · ОШИБОК ЧТЕНИЯ: {_modCatalog.Errors.Count}" : string.Empty);
    }

    private void ImportModPackButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        var dialog = new OpenFileDialog
        {
            Title = "ИМПОРТ ПАКА МОДОВ",
            Filter = "ZIP-архивы (*.zip)|*.zip|Все файлы (*.*)|*.*"
        };
        if (dialog.ShowDialog() != true) return;

        ModPackageResult result = ModAssetService.ImportPackages(dialog.FileName);
        RefreshModPacks();
        ModPackStatusTextBlock.Text = result.Success
            ? $"ИМПОРТИРОВАНО: {string.Join(", ", result.PackIds)}"
            : "ОШИБКА ИМПОРТА: " + string.Join(" · ", result.Errors);
        _sound?.Play(result.Success ? SoundEffect.CmdOk : SoundEffect.CmdError);
    }

    private void ExportModPacksButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_modCatalog.Packs.Count == 0)
        {
            ModPackStatusTextBlock.Text = "НЕТ УСТАНОВЛЕННЫХ ПАКОВ ДЛЯ ЭКСПОРТА.";
            return;
        }

        var selected = ModPacksList.SelectedItem as ModPackViewModel;
        string[] ids = selected is null
            ? _modCatalog.Packs.Select(p => p.Id).ToArray()
            : [selected.Pack.Id];
        var dialog = new SaveFileDialog
        {
            Title = "ЭКСПОРТ ПАКОВ МОДОВ",
            Filter = "ZIP-архивы (*.zip)|*.zip",
            FileName = selected is null ? "capricorn-mods.zip" : selected.Pack.Id + ".zip"
        };
        if (dialog.ShowDialog() != true) return;

        ModPackageResult result = ModAssetService.ExportPackages(ids, dialog.FileName);
        ModPackStatusTextBlock.Text = result.Success
            ? $"ЭКСПОРТИРОВАНО: {string.Join(", ", result.PackIds)}"
            : "ОШИБКА ЭКСПОРТА: " + string.Join(" · ", result.Errors);
        _sound?.Play(result.Success ? SoundEffect.CmdOk : SoundEffect.CmdError);
    }

    private void ToggleModPackButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (ModPacksList.SelectedItem is not ModPackViewModel item)
        {
            ModPackStatusTextBlock.Text = "ВЫБЕРИТЕ ПАК В СПИСКЕ.";
            return;
        }

        bool enable = !item.Pack.Manifest.Enabled;
        bool ok = ModAssetService.SetModEnabled(item.Pack.Id, enable);
        RefreshModPacks();
        ModPackStatusTextBlock.Text = ok
            ? $"ПАК '{item.Pack.Id}': {(enable ? "ВКЛЮЧЁН" : "ОТКЛЮЧЁН")}."
            : "НЕ УДАЛОСЬ ИЗМЕНИТЬ СОСТОЯНИЕ ПАКА.";
        _sound?.Play(ok ? SoundEffect.CmdOk : SoundEffect.CmdError);
    }

    private void RefreshModPacksButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        RefreshModPacks();
    }

    private void ModPacksList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ModPacksList.SelectedItem is ModPackViewModel item)
            ModPackStatusTextBlock.Text = $"{item.DisplayLine} · {item.DetailsLine}";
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
        PerformanceIslandEnabledCheckBox.IsChecked = settings.PerformanceIslandEnabled;
        MusicAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.MusicIslandAnchor);
        BatteryAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.BatteryIslandAnchor);
        PerformanceAnchorComboBox.SelectedIndex = GetAnchorIndex(settings.PerformanceIslandAnchor);
        FocusModeEnabledCheckBox.IsChecked = settings.FocusModeEnabled;
        TtsEnabledCheckBox.IsChecked = settings.TtsEnabled;
        TtsVoiceComboBox.IsEnabled = settings.TtsEnabled;
        int ttsRate = Math.Clamp(settings.TtsRatePercent, 80, 200);
        TtsRateSlider.Value = ttsRate;
        TtsRateLabel.Text = $"[{ttsRate}%]";
        TtsRateSlider.IsEnabled = settings.TtsEnabled;
        int ttsIndex = _ttsVoiceIds.IndexOf(settings.TtsVoiceId);
        if (ttsIndex >= 0) TtsVoiceComboBox.SelectedIndex = ttsIndex;
        SelfReminderEnabledCheckBox.IsChecked = settings.SelfReminderEnabled;
        SelfReminderMinSlider.IsEnabled = settings.SelfReminderEnabled;
        SelfReminderMaxSlider.IsEnabled = settings.SelfReminderEnabled;
        IslandsTransparentCheckBox.IsChecked = settings.IslandsTransparent;
        WindowsTransparentCheckBox.IsChecked = settings.WindowsTransparent;
        EffectsSelectedMonitorCheckBox.IsChecked = settings.EffectsOnSelectedMonitorOnly;
        AutoUpdateCheckBox.IsChecked = settings.AutoCheckUpdates;
        AutoDownloadUpdatesCheckBox.IsChecked = settings.AutoDownloadUpdates;
        UpdateAutoDownloadAvailability();
        ResourceLimitCheckBox.IsChecked = settings.ResourceLimitEnabled;
        ApplyPrankOptionsToUi(PrankOptions.FromSettings(settings));
        _isInitialized = true;
        SyncReminderCountdownTimer();
    }
}
