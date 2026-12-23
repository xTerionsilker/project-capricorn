using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class AppCoordinator : IHudCoordinator
{
    private readonly ICharacterView _window;
    private readonly IUiDispatcher _dispatcher;
    private readonly ISettingsService _settingsService;
    private readonly IAutoStartService _autoStartService;
    private readonly IUsbTriggerService _usbTriggerService;
    private readonly AppSettings _settings;

    private readonly ISoundPlayer _soundService;
    private readonly ISpeechBubblePresenter _bubbleService;
    private readonly IMusicMediaService _musicService;
    private readonly WakeWordDetector _wakeWordDetector = new();
    private readonly VoiceAliasMemoryService _voiceAliases = new();
    private readonly CommandDispatcher _commandDispatcher;
    private readonly ISpeechRecognitionFactory _speechFactory;
    private ISpeechRecognitionService? _speechService;
    private CancellationTokenSource? _speechCts;

    private readonly ITrayIconService _trayService;
    private readonly IScreenGlitchService _screenGlitchService;
    private readonly IDiscordRichPresenceService _discordRpcService;
    private readonly IUpdateService _updateService;
    private readonly IDeviceBatteryService _batteryService;
    private readonly IResourceLimiterService _resourceLimiter;
    private readonly IUninstallService _uninstallService;
    private readonly IGlobalHotkeyService _hotkeyService;
    private readonly IFocusModeService _focusMode;
    private readonly IPerformanceService _performance;
    private readonly IExternalUrlOpenerService _urlOpener;
    private readonly IDefenderExclusionService _defenderExclusion;
    private readonly IReminderService _reminders;
    private readonly ICalendarService _calendar;
    private readonly IHudWindowHost _windowHost;
    private readonly string _appVersion;
    private PlannerAlert? _activePlannerAlert;

    private UpdateInfo? _pendingUpdateInfo;
    private bool _isAutoUpdating;

    private readonly IUiTimer _mediaPollTimer;
    private readonly IUiTimer _batteryPollTimer;
    private readonly IUiTimer _selfReminderTimer;
    private readonly IUiTimer _fullscreenCheckTimer;
    private readonly IUiTimer _usbWatchTimer;
    private readonly IUiTimer _transcriptHideTimer;
    private readonly IUiTimer _performancePollTimer;
    private readonly IUiTimer _plannerTimer;
    private readonly Random _rand = new();
    private DateTimeOffset? _nextSelfReminderUtc;

    private readonly bool _launchedViaUsb;
    private readonly string? _usbTriggerSerial;
    private bool _isUsbCheckInFlight;
    private bool _isMusicPlaying;
    private bool _isMediaPollInFlight;
    private bool _isBatteryPollInFlight;
    private bool _isPerformancePollInFlight;
    private bool _isFullscreenAppActive;
    private bool _isShuttingDown;
    private bool _disposed;
    private bool _isCharacterOnScreen;
    private bool _isSpeechListening;
    private bool _isWakeSessionActive;
    private bool _suppressSettingsSave;
    private (double Left, double Top, double Width, double Height)? _lastTranscriptAnchor;

    public AppSettings Settings => _settings;
    public ISoundPlayer Sound => _soundService;
    public ISpeechBubblePresenter Bubble => _bubbleService;
    public IScreenGlitchService ScreenGlitch => _screenGlitchService;
    public bool HasPendingSelection => _commandDispatcher.HasPendingSelection;

    public AppCoordinator(
        ICharacterView window,
        IUiDispatcher dispatcher,
        AppCoordinatorServices services,
        bool launchedViaUsb = false,
        string? usbTriggerSerial = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        ArgumentNullException.ThrowIfNull(services);
        _settingsService = services.SettingsService;
        _soundService = services.SoundPlayer;
        _bubbleService = services.BubblePresenter;
        _musicService = services.MusicService;
        _updateService = services.UpdateService;
        _screenGlitchService = services.ScreenGlitchService;
        _windowHost = services.WindowHost;
        _speechFactory = services.SpeechFactory;
        _autoStartService = services.AutoStart;
        _usbTriggerService = services.UsbTrigger;
        _trayService = services.TrayIcon;
        _discordRpcService = services.DiscordRpc;
        _batteryService = services.DeviceBattery;
        _resourceLimiter = services.ResourceLimiter;
        _uninstallService = services.UninstallService;
        _hotkeyService = services.HotkeyService;
        _focusMode = services.FocusMode;
        _performance = services.Performance;
        _urlOpener = services.UrlOpener;
        _defenderExclusion = services.DefenderExclusion;
        _reminders = services.Reminders;
        _calendar = services.Calendar;
        _appVersion = services.AppVersion;

        _mediaPollTimer = _dispatcher.CreateTimer();
        _batteryPollTimer = _dispatcher.CreateTimer();
        _selfReminderTimer = _dispatcher.CreateTimer();
        _fullscreenCheckTimer = _dispatcher.CreateTimer();
        _usbWatchTimer = _dispatcher.CreateTimer();
        _transcriptHideTimer = _dispatcher.CreateTimer();
        _performancePollTimer = _dispatcher.CreateTimer();
        _plannerTimer = _dispatcher.CreateTimer();
        _settings = _settingsService.Load();
        _launchedViaUsb = launchedViaUsb;
        _usbTriggerSerial = !string.IsNullOrWhiteSpace(usbTriggerSerial)
            ? usbTriggerSerial.Trim().ToUpperInvariant()
            : _settings.UsbTriggerVolumeSerial?.Trim().ToUpperInvariant();
        _musicService.Provider = _settings.MusicProvider;
        _musicService.TrackChanged += OnMusicTrackChanged;
        _soundService.IsEnabled = _settings.SoundEnabled;
        _soundService.Volume = _settings.SoundVolume;
        _wakeWordDetector.FuzzyEnabled = _settings.VoiceFuzzyMatchingEnabled;
        _commandDispatcher = new CommandDispatcher(
            _musicService,
            _bubbleService,
            services.RegistryAudit,
            services.TempCleanup,
            services.VolumeService,
            services.PowerService,
            services.ProgramLauncher,
            services.ProcessKiller,
            services.BrowserCleanup,
            _soundService,
            urlOpener: _urlOpener,
            checkUpdates: CheckForUpdatesManualAsync,
            onDetailedOutput: WriteToCommandTerminal,
            shutdownApp: () => _dispatcher.BeginInvoke(_window.ShutdownWithAnimation),
            executePowerWithAnimation: ExecutePowerWithAnimation,
            youTube: services.YouTubeService,
            focusMode: _focusMode,
            performance: _performance,
            launchPresetsProvider: () => _settings.LaunchPresets,
            reminders: _reminders,
            calendar: _calendar,
            plannerAlertHandler: HandlePlannerAlertVoiceResponse,
            openPlanner: OpenSettingsToPlannerTab,
            voiceAliases: _voiceAliases,
            fuzzyMatchingEnabledProvider: () => _settings.VoiceFuzzyMatchingEnabled);
    }

    public void Initialize()
    {
        _trayService.LeftClicked += () => _dispatcher.Invoke(() =>
        {
            if (!_isShuttingDown && !_disposed) _window.ToggleOrBringCapri();
        });
        _trayService.RightClicked += () => _dispatcher.Invoke(() =>
        {
            if (!_isShuttingDown && !_disposed) OpenSettingsWindow();
        });
        _trayService.BalloonClicked += () => _dispatcher.Invoke(() =>
        {
            if (!_isShuttingDown && !_disposed) OpenPendingUpdateDialog();
        });
        _trayService.FocusPanicRequested += () => _dispatcher.Invoke(() =>
        {
            if (_isShuttingDown || _disposed || !_focusMode.IsEnabled) return;
            OnFocusModeChanged(false);
            _bubbleService.Show(CapriPhrases.FocusModeOff, "[FOCUS]", "OFF", 3);
        });

        _screenGlitchService.SetTargetMonitorBounds(GetGlitchTargetBounds());
        _screenGlitchService.SetLevel(_settings.ScreenGlitchLevel);

        _focusMode.StateChanged += OnFocusModeStateChanged;
        OnFocusModeStateChanged(_focusMode.IsEnabled);

        _windowHost.ApplyIslandAnchors(IslandAnchors.FromSettings(_settings));
        _windowHost.EnsureMusicIslandCreated(_musicService, _soundService);
        _mediaPollTimer.Tick += (_, _) => _ = RefreshMediaStateAsync();
        _discordRpcService.SetEnabled(_settings.DiscordRpcEnabled);
        UpdateMediaPollingState();

        _windowHost.EnsureBatteryIslandCreated();
        _batteryPollTimer.Tick += (_, _) => _ = RefreshBatteryStateAsync();
        UpdateBatteryPollingState();

        _windowHost.EnsurePerformanceIslandCreated();
        _performancePollTimer.Tick += (_, _) => _ = RefreshPerformanceStateAsync();
        UpdatePollIntervals();
        UpdatePerformancePollingState();

        _selfReminderTimer.Tick += SelfReminderTimer_Tick;
        ScheduleNextSelfReminder();

        InitializePlanner();

        _fullscreenCheckTimer.Tick += (_, _) => CheckFullscreenAppState();
        _fullscreenCheckTimer.Start();
        CheckFullscreenAppState();

        _transcriptHideTimer.Interval = TimeSpan.FromSeconds(5);
        _transcriptHideTimer.Tick += (_, _) =>
        {
            if (_wakeWordDetector.IsInActiveWindow || _commandDispatcher.HasPendingSelection) return;
            _transcriptHideTimer.Stop();
            _isWakeSessionActive = false;
            SyncTranscriptWindowState();
        };

        ApplyResourceLimit(_settings.ResourceLimitEnabled, isInitialStartup: true);
        if (!_settings.ResourceLimitEnabled) StartSpeechRecognition(_settings.SpeechEngine);

        _hotkeyService.HotkeyPressed += OnHotkeyPressed;
        _hotkeyService.SyncHotkeys(_settings.Keybinds);

        if (_launchedViaUsb && !string.IsNullOrWhiteSpace(_usbTriggerSerial))
        {
            _usbWatchTimer.Tick += (_, _) => _ = CheckUsbDrivePresenceAsync();
            _usbWatchTimer.Start();
        }

        _ = CheckForUpdatesOnStartupAsync();
    }

    public void ShowFirstRunIntrusion()
    {
        if (_settings.FirstRunCompleted || _isShuttingDown || _disposed) return;

        try
        {
            _windowHost.ShowFirstRunIntrusionOverlay(
                GetGlitchTargetBounds(),
                _soundService,
                () => _screenGlitchService.TriggerBurst(ScreenGlitchLevel.Strong, 260),
                CompleteFirstRunIntrusion);
        }
        catch
        {
            // Оверлей не поднялся — не оставляем Капри невидимой и помечаем первый запуск пройденным.
            CompleteFirstRunIntrusion();
        }
    }

    private void CompleteFirstRunIntrusion()
    {
        if (!_settings.FirstRunCompleted)
        {
            _settings.FirstRunCompleted = true;
            SaveSettings();
        }

        if (_isShuttingDown || _disposed) return;
        _dispatcher.BeginInvoke(() => _window.PlayStartupMaterialize(isFirstRun: true));
    }

    public async Task CheckUsbDrivePresenceAsync()
    {
        if (!_launchedViaUsb || _isShuttingDown || _isUsbCheckInFlight) return;
        string? targetSerial = _usbTriggerSerial;
        if (string.IsNullOrWhiteSpace(targetSerial)) return;

        _isUsbCheckInFlight = true;
        try
        {
            bool isPresent = await Task.Run(() => _usbTriggerService.IsTargetDrivePresent(targetSerial));
            if (!isPresent && !_isShuttingDown && _dispatcher.IsAvailable)
            {
                await _dispatcher.BeginInvoke(() =>
                {
                    if (!_isShuttingDown) _window.ShutdownWithAnimation();
                });
            }
        }
        finally
        {
            _isUsbCheckInFlight = false;
        }
    }

    public void OpenSettingsWindow() => _windowHost.ShowOrActivateSettingsWindow(BuildSettingsWindowRequest());

    private SettingsWindowRequest BuildSettingsWindowRequest(int initialTabIndex = 0) => new(
        _settings.ScalePercent,
        _settings.IdleTimeoutSeconds,
        _settings.ScreenGlitchLevel,
        _settings.SpeechEngine,
        _settings.SoundEnabled,
        _settings.SoundVolume,
        _settings.DiscordRpcEnabled,
        OnScaleChanged,
        OnTimeoutChanged,
        OnGlitchLevelChanged,
        OnSpeechEngineChanged,
        OnSoundSettingsChanged,
        OnDiscordRpcChanged,
        _soundService,
        _settings.AutoCheckUpdates,
        OnAutoCheckUpdatesChanged,
        _settings.AutoDownloadUpdates,
        OnAutoDownloadUpdatesChanged,
        CheckForUpdatesManualAsync,
        _settings.MicrophoneDeviceName,
        OnMicrophoneChanged,
        _settings.MicrophoneGain,
        OnMicrophoneGainChanged,
        _settings.SelectedMonitorDeviceName,
        OnMonitorChanged,
        _settings.EffectsOnSelectedMonitorOnly,
        OnEffectsOnSelectedMonitorOnlyChanged,
        _autoStartService.IsEnabled,
        OnAutoStartChanged,
        OpenCommandTerminalWindow,
        _window.ShutdownWithAnimation,
        DiscordPresenceOptions.FromSettings(_settings),
        OnDiscordOptionsChanged,
        _settings.MusicIslandEnabled,
        OnMusicIslandChanged,
        _settings.BatteryIslandEnabled,
        _settings.BatteryLowThresholdPercent,
        OnBatteryIslandChanged,
        _settings.MusicProvider,
        OnMusicProviderChanged,
        _settings.SelfReminderEnabled,
        _settings.SelfReminderMinMinutes,
        _settings.SelfReminderMaxMinutes,
        OnSelfReminderChanged,
        _settings.ResourceLimitEnabled,
        OnResourceLimitChanged,
        _settings.Keybinds,
        OnKeybindsChanged,
        () => _hotkeyService.FailedBindIds,
        GetRemainingSelfReminderTime,
        PerformFullUninstall,
        _settings.UsbTriggerVolumeSerial,
        _settings.UsbTriggerDriveLabel,
        _usbTriggerService.GetRemovableDrives,
        OnUsbTriggerSaved,
        _settings.FocusModeEnabled,
        OnFocusModeChanged,
        _settings.PerformanceIslandEnabled,
        OnPerformanceIslandChanged,
        IslandAnchors.FromSettings(_settings),
        OnIslandAnchorsChanged,
        ResetAllSettings,
        _updateService,
        _urlOpener,
        _settings.LaunchPresets,
        OnLaunchPresetsChanged,
        _defenderExclusion,
        _reminders,
        _calendar,
        initialTabIndex,
        _settings.VoiceFuzzyMatchingEnabled,
        OnVoiceFuzzyMatchingChanged);

    private bool OnAutoStartChanged(bool enabled)
    {
        if (_autoStartService.TrySetEnabled(enabled, out string? errorMessage)) return true;

        _soundService.Play(SoundEffect.CmdError);
        _bubbleService.Show(CapriPhrases.AutoStartError(errorMessage), "[SYS::ERROR]", "FAILED", 4);
        return false;
    }

    private bool OnUsbTriggerSaved(UsbDriveInfo? drive)
    {
        if (_usbTriggerService.TryConfigure(drive?.VolumeSerial, out string? errorMessage))
        {
            _settings.UsbTriggerVolumeSerial = drive?.VolumeSerial;
            _settings.UsbTriggerDriveLabel = drive?.DisplayLabel;
            SaveSettings();

            _soundService.Play(SoundEffect.CmdOk);
            string message = drive != null ? CapriPhrases.UsbTriggerSaved(drive.DisplayLabel) : CapriPhrases.UsbTriggerDisabled;
            _bubbleService.Show(message, "[USB_TRIGGER]", drive != null ? "ARMED" : "OFF", 4);
            return true;
        }

        _soundService.Play(SoundEffect.CmdError);
        _bubbleService.Show(CapriPhrases.UsbTriggerError(errorMessage), "[SYS::ERROR]", "FAILED", 4);
        return false;
    }

    public AppSettings ResetAllSettings()
    {
        AppSettings defaults = _settingsService.Reset();
        _settings.SkippedUpdateVersion = null;
        _settings.LastUpdateCheckUtc = null;
        _settings.FirstRunCompleted = false;
        _settings.UsbTriggerVolumeSerial = null;
        _settings.UsbTriggerDriveLabel = null;
        _usbTriggerService.TryConfigure(null, out _);
        _autoStartService.TrySetEnabled(false, out _);

        _suppressSettingsSave = true;
        try
        {
            OnScaleChanged(defaults.ScalePercent);
            OnTimeoutChanged(defaults.IdleTimeoutSeconds);
            OnSelfReminderChanged(defaults.SelfReminderEnabled, defaults.SelfReminderMinMinutes, defaults.SelfReminderMaxMinutes);
            OnGlitchLevelChanged(defaults.ScreenGlitchLevel);
            OnResourceLimitChanged(defaults.ResourceLimitEnabled);
            OnSpeechEngineChanged(defaults.SpeechEngine);
            OnMicrophoneChanged(defaults.MicrophoneDeviceName);
            OnMicrophoneGainChanged(defaults.MicrophoneGain);
            OnMonitorChanged(defaults.SelectedMonitorDeviceName);
            OnEffectsOnSelectedMonitorOnlyChanged(defaults.EffectsOnSelectedMonitorOnly);
            OnSoundSettingsChanged(defaults.SoundEnabled, defaults.SoundVolume);
            OnVoiceFuzzyMatchingChanged(defaults.VoiceFuzzyMatchingEnabled);
            OnDiscordRpcChanged(defaults.DiscordRpcEnabled);
            OnDiscordOptionsChanged(DiscordPresenceOptions.FromSettings(defaults));
            OnMusicIslandChanged(defaults.MusicIslandEnabled);
            OnMusicProviderChanged(defaults.MusicProvider);
            OnBatteryIslandChanged(defaults.BatteryIslandEnabled, defaults.BatteryLowThresholdPercent);
            OnAutoCheckUpdatesChanged(defaults.AutoCheckUpdates);
            OnAutoDownloadUpdatesChanged(defaults.AutoDownloadUpdates);
            OnFocusModeChanged(defaults.FocusModeEnabled);
            OnPerformanceIslandChanged(defaults.PerformanceIslandEnabled);
            OnIslandAnchorsChanged(IslandAnchors.FromSettings(defaults));
            OnKeybindsChanged(defaults.Keybinds);
        }
        finally
        {
            _suppressSettingsSave = false;
        }

        _settingsService.Save(_settings);
        _bubbleService.Show("Все настройки сброшены к значениям по умолчанию.", "[SYS//RESET]", "DONE", 3);
        return _settings;
    }

    private void SaveSettings()
    {
        if (!_suppressSettingsSave) _settingsService.Save(_settings);
    }

    public async void PerformFullUninstall()
    {
        _suppressSettingsSave = true;
        PrepareForShutdown();
        _fullscreenCheckTimer.Stop();
        _mediaPollTimer.Stop();
        _batteryPollTimer.Stop();
        _performancePollTimer.Stop();
        _transcriptHideTimer.Stop();

        var speechService = _speechService;
        _speechService = null;
        if (speechService != null)
        {
            speechService.SpeechRecognized -= OnSpeechRecognized;
            speechService.StatusReported -= OnSpeechStatusReported;
            try { speechService.Dispose(); } catch { }
        }

        _trayService.Dispose();
        _discordRpcService.Dispose();
        _hotkeyService.Dispose();
        _soundService.Dispose();

        await _settingsService.FlushAsync();
        var cleanupErrors = new List<string>();
        UninstallResult uninstallResult;
        try
        {
            uninstallResult = _uninstallService.ExecuteUninstall(
                removeAutoStart: () =>
                {
                    if (!_autoStartService.TrySetEnabled(false, out string? autoStartError))
                    {
                        cleanupErrors.Add($"Автозапуск: {autoStartError ?? "неизвестная ошибка"}");
                    }

                    if (!_usbTriggerService.TryConfigure(null, out string? usbError))
                    {
                        cleanupErrors.Add($"USB-триггер: {usbError ?? "неизвестная ошибка"}");
                    }
                },
                removeDefenderExclusion: () =>
                {
                    if (!_defenderExclusion.TryRemoveExclusion(_defenderExclusion.AppFolderPath, out string? defenderError))
                    {
                        cleanupErrors.Add($"Исключение Defender: {defenderError ?? "неизвестная ошибка"}");
                    }
                });
        }
        catch (Exception ex)
        {
            uninstallResult = new UninstallResult([ex.Message], SelfDeleteLaunched: false);
        }

        cleanupErrors.InsertRange(0, uninstallResult.Errors);

        if (cleanupErrors.Count > 0)
        {
            // Не выдаём частичное удаление за полное: предупреждаем и даём прочитать перед выходом.
            string detail = string.Join("\n", cleanupErrors.Take(3));
            if (cleanupErrors.Count > 3)
            {
                detail += $"\n…и ещё {cleanupErrors.Count - 3}";
            }

            try
            {
                _bubbleService.Show(
                    $"Не всё удалось удалить автоматически:\n{detail}\nОстатки можно удалить вручную.",
                    "[SYS//UNINSTALL]", "WARN", 5);
                await Task.Delay(5000);
            }
            catch
            {
            }
        }

        _window.AllowImmediateClose();
        _windowHost.ShutdownApplication();
    }

    public void PrepareForShutdown()
    {
        _isShuttingDown = true;
        _nextSelfReminderUtc = null;
        _selfReminderTimer.Stop();
        _plannerTimer.Stop();
        _activePlannerAlert = null;
        _usbWatchTimer.Stop();
        _transcriptHideTimer.Stop();
        _windowHost.CloseAllSecondaryWindows(includeSettingsAndTerminal: true);
        _bubbleService.Close();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _isShuttingDown = true;
        _musicService.TrackChanged -= OnMusicTrackChanged;
        _reminders.Changed -= OnPlannerDataChanged;
        _calendar.Changed -= OnPlannerDataChanged;
        _windowHost.CloseAllSecondaryWindows(includeSettingsAndTerminal: false);
        _focusMode.StateChanged -= OnFocusModeStateChanged;
        _settingsService.FlushAsync().GetAwaiter().GetResult();

        IUiTimer[] timers =
        [
            _selfReminderTimer, _fullscreenCheckTimer, _usbWatchTimer,
            _mediaPollTimer, _batteryPollTimer, _transcriptHideTimer, _performancePollTimer, _plannerTimer
        ];
        foreach (var timer in timers)
        {
            timer.Stop();
            timer.Dispose();
        }
        DisposeSpeechResourcesAsync();
        _discordRpcService.Dispose();
        _hotkeyService.Dispose();
        _screenGlitchService.Dispose();
        _trayService.Dispose();
        _soundService.Dispose();
        _bubbleService.Close();
        GC.SuppressFinalize(this);
    }

    private void DisposeSpeechResourcesAsync()
    {
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        _speechCts = null;

        var speechService = _speechService;
        _speechService = null;
        if (speechService == null) return;

        speechService.SpeechRecognized -= OnSpeechRecognized;
        speechService.StatusReported -= OnSpeechStatusReported;
        _ = Task.Run(() => { try { speechService.Dispose(); } catch { } });
    }
}
