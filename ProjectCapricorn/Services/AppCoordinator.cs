using System.Windows;
using System.Windows.Threading;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Views;

namespace ProjectCapricorn.Services;

public sealed class AppCoordinator : IHudCoordinator
{
    private readonly ICharacterView _window;
    private readonly IUiDispatcher _dispatcher;
    private readonly ISettingsService _settingsService;
    private readonly AutoStartService _autoStartService = new();
    private readonly UsbTriggerService _usbTriggerService = new();
    private readonly AppSettings _settings;

    private readonly ISoundPlayer _soundService;
    private readonly ISpeechBubblePresenter _bubbleService;
    private readonly IMusicMediaService _musicService;
    private readonly WakeWordDetector _wakeWordDetector = new();
    private readonly CommandDispatcher _commandDispatcher;
    private ISpeechRecognitionService? _speechService;
    private CancellationTokenSource? _speechCts;

    private readonly TrayIconService _trayService = new();
    private readonly IScreenGlitchService _screenGlitchService;
    private readonly DiscordRichPresenceService _discordRpcService = new();
    private readonly IUpdateService _updateService;
    private readonly DeviceBatteryService _batteryService = new();
    private readonly CapriPrankService _prankService = new();
    private readonly ResourceLimiterService _resourceLimiter = new();
    private readonly UninstallService _uninstallService = new();
    private readonly GlobalHotkeyService _hotkeyService = new();

    private SettingsWindow? _activeSettingsWindow;
    private CommandTerminalWindow? _activeTerminalWindow;
    private UpdateDialogWindow? _activeUpdateDialog;
    private UpdateInfo? _pendingUpdateInfo;
    private MusicIslandWindow? _musicIslandWindow;
    private BatteryIslandWindow? _batteryIslandWindow;
    private readonly List<WinlockerOverlayWindow> _activeWinlockerWindows = [];
    private PowerTransitionOverlayWindow? _activePowerOverlayWindow;

    private readonly DispatcherTimer _mediaPollTimer = new();
    private readonly DispatcherTimer _batteryPollTimer = new();
    private readonly DispatcherTimer _selfReminderTimer = new();
    private readonly DispatcherTimer _fullscreenCheckTimer = new();
    private readonly DispatcherTimer _usbWatchTimer = new();
    private readonly DispatcherTimer _transcriptHideTimer = new();
    private readonly Random _rand = new();
    private DateTimeOffset? _nextSelfReminderUtc;

    private readonly bool _launchedViaUsb;
    private readonly string? _usbTriggerSerial;
    private bool _isUsbCheckInFlight;
    private bool _isMediaPollInFlight;
    private bool _isBatteryPollInFlight;
    private bool _isFullscreenAppActive;
    private bool _isShuttingDown;
    private bool _disposed;
    private bool _isCharacterOnScreen;
    private bool _isSpeechListening;
    private bool _isWakeSessionActive;
    private SpeechTranscriptWindow? _transcriptWindow;
    private (double Left, double Top, double Width, double Height)? _lastTranscriptAnchor;

    public AppSettings Settings => _settings;
    public ISoundPlayer Sound => _soundService;
    public ISpeechBubblePresenter Bubble => _bubbleService;
    public IScreenGlitchService ScreenGlitch => _screenGlitchService;
    public bool HasPendingSelection => _commandDispatcher.HasPendingSelection;
    public void ResetWakeWord()
    {
        _wakeWordDetector.Reset();
        _isWakeSessionActive = false;
        _transcriptHideTimer.Stop();
        SyncTranscriptWindowState();
    }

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
        _settings = _settingsService.Load();
        _launchedViaUsb = launchedViaUsb;
        _usbTriggerSerial = !string.IsNullOrWhiteSpace(usbTriggerSerial)
            ? usbTriggerSerial.Trim().ToUpperInvariant()
            : _settings.UsbTriggerVolumeSerial?.Trim().ToUpperInvariant();
        _musicService.Provider = _settings.MusicProvider;
        _soundService.IsEnabled = _settings.SoundEnabled;
        _soundService.Volume = _settings.SoundVolume;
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
            checkUpdates: CheckForUpdatesManualAsync,
            onDetailedOutput: WriteToCommandTerminal,
            shutdownApp: () => _dispatcher.BeginInvoke(_window.ShutdownWithAnimation),
            executePowerWithAnimation: ExecutePowerWithAnimation);
    }

    public void Initialize()
    {
        _window.AttachHostServices(_trayService, _hotkeyService);
        _trayService.LeftClicked += () => _dispatcher.Invoke(_window.ToggleOrBringCapri);
        _trayService.RightClicked += () => _dispatcher.Invoke(OpenSettingsWindow);
        _trayService.BalloonClicked += () => _dispatcher.Invoke(OpenPendingUpdateDialog);

        _screenGlitchService.SetTargetMonitorBounds(ToScreenBounds(GetGlitchTargetBounds()));
        _screenGlitchService.SetLevel(_settings.ScreenGlitchLevel);
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);

        _musicIslandWindow = new MusicIslandWindow(_musicService, _soundService);
        _mediaPollTimer.Interval = TimeSpan.FromSeconds(1);
        _mediaPollTimer.Tick += (_, _) => _ = RefreshMediaStateAsync();
        _discordRpcService.SetEnabled(_settings.DiscordRpcEnabled);
        UpdateMediaPollingState();

        _batteryIslandWindow = new BatteryIslandWindow();
        _batteryPollTimer.Interval = TimeSpan.FromSeconds(30);
        _batteryPollTimer.Tick += (_, _) => _ = RefreshBatteryStateAsync();
        UpdateBatteryPollingState();

        _selfReminderTimer.Tick += SelfReminderTimer_Tick;
        ScheduleNextSelfReminder();

        _prankService.SetOptions(PrankOptions.FromSettings(_settings));
        _prankService.WinlockerRequested += OnWinlockerRequested;
        _prankService.WinlockerCloseRequested += OnWinlockerCloseRequested;

        _fullscreenCheckTimer.Interval = TimeSpan.FromSeconds(2);
        _fullscreenCheckTimer.Tick += (_, _) => CheckFullscreenAppState();
        _fullscreenCheckTimer.Start();
        CheckFullscreenAppState();

        _transcriptHideTimer.Interval = TimeSpan.FromSeconds(5);
        _transcriptHideTimer.Tick += (_, _) =>
        {
            if (_wakeWordDetector.IsInActiveWindow || _commandDispatcher.HasPendingSelection)
            {
                return;
            }

            _transcriptHideTimer.Stop();
            _isWakeSessionActive = false;
            SyncTranscriptWindowState();
        };

        ApplyResourceLimit(_settings.ResourceLimitEnabled, isInitialStartup: true);
        if (!_settings.ResourceLimitEnabled)
        {
            StartSpeechRecognition(_settings.SpeechEngine);
        }

        _hotkeyService.HotkeyPressed += OnHotkeyPressed;
        _hotkeyService.SyncHotkeys(_settings.Keybinds);

        if (_launchedViaUsb && !string.IsNullOrWhiteSpace(_usbTriggerSerial))
        {
            _usbWatchTimer.Interval = TimeSpan.FromSeconds(3);
            _usbWatchTimer.Tick += (_, _) => _ = CheckUsbDrivePresenceAsync();
            _usbWatchTimer.Start();
        }

        _ = CheckForUpdatesOnStartupAsync();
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
                    if (!_isShuttingDown)
                    {
                        _window.ShutdownWithAnimation();
                    }
                });
            }
        }
        finally
        {
            _isUsbCheckInFlight = false;
        }
    }

    private void OnSpeechRecognized(string rawText)
    {
        if (!_wakeWordDetector.ProcessInput(rawText, out string? commandText, out bool isWakeTriggered))
        {
            if (_commandDispatcher.HasPendingSelection)
            {
                string trimmedRaw = rawText.Trim();
                if (!string.IsNullOrEmpty(trimmedRaw) && _dispatcher.IsAvailable)
                {
                    _ = _dispatcher.BeginInvoke(() =>
                    {
                        if (!_dispatcher.IsAvailable) return;
                        ShowWakeTranscript(trimmedRaw);
                        if (_commandDispatcher.TryHandlePendingSelectionInput(trimmedRaw))
                        {
                            _window.ResetIdleTimer();
                            ScheduleNextSelfReminder();
                        }
                    });
                }
            }
            return;
        }

        if (!_dispatcher.IsAvailable) return;

        _ = _dispatcher.BeginInvoke(() =>
        {
            if (!_dispatcher.IsAvailable) return;
            _window.ResetIdleTimer();
            ScheduleNextSelfReminder();
            if (_window.IsDeparted)
            {
                _window.ArriveWithLightning(suppressDefaultArrivalMessage: true);
            }

            ShowWakeTranscript(rawText);

            if (isWakeTriggered && string.IsNullOrEmpty(commandText))
            {
                _soundService.Play(SoundEffect.WakePing);
                _bubbleService.Show(CapriPhrases.Listening, "[CAPRI//LISTEN]", "ACTIVE", 5, SpeechBubblePriority.Command);
            }
            else if (!string.IsNullOrEmpty(commandText))
            {
                _commandDispatcher.Execute(commandText);
            }
        });
    }

    private void ShowWakeTranscript(string rawText)
    {
        if (_isShuttingDown || _disposed) return;
        _isWakeSessionActive = true;
        SyncTranscriptWindowState();
        _transcriptWindow?.SetTranscript(rawText);
        _transcriptHideTimer.Stop();
        _transcriptHideTimer.Start();
    }

    private void OnSpeechStatusReported(string msg, string status)
    {
        _bubbleService.Show(msg, "[CAPRI//VOICE]", status, 3, SpeechBubblePriority.Ambient);

        if (string.Equals(status, "READY", StringComparison.OrdinalIgnoreCase))
        {
            _isSpeechListening = true;
        }
        else if (status is "WARN" or "ERROR")
        {
            _isSpeechListening = false;
        }

        if (_dispatcher.IsAvailable)
        {
            _ = _dispatcher.BeginInvoke(SyncTranscriptWindowState);
        }
    }

    public void SetCharacterOnScreen(bool isOnScreen)
    {
        _isCharacterOnScreen = isOnScreen;
        SyncTranscriptWindowState();
    }

    public void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight)
    {
        _lastTranscriptAnchor = (petLeft, petTop, petWidth, petHeight);
        _transcriptWindow?.UpdatePosition(petLeft, petTop, petWidth, petHeight);
    }

    private void SyncTranscriptWindowState()
    {
        if (!_dispatcher.IsAvailable || _disposed) return;

        bool shouldShow = !_isShuttingDown && _isCharacterOnScreen && _isSpeechListening && _isWakeSessionActive;
        if (shouldShow)
        {
            _transcriptWindow ??= new SpeechTranscriptWindow();
            if (_lastTranscriptAnchor is { } anchor)
            {
                _transcriptWindow.UpdatePosition(anchor.Left, anchor.Top, anchor.Width, anchor.Height);
            }

            string engineLabel = _settings.SpeechEngine switch
            {
                SpeechRecognitionEngine.Whisper => "WHISPER",
                SpeechRecognitionEngine.Sherpa => "SHERPA",
                SpeechRecognitionEngine.GigaAM => "GIGAAM-V4",
                _ => "VOSK"
            };
            _transcriptWindow.SetActive(true, engineLabel);
        }
        else
        {
            _transcriptWindow?.SetActive(false);
        }
    }

    private void StopSpeechRecognition()
    {
        _isSpeechListening = false;
        _isWakeSessionActive = false;
        _transcriptHideTimer.Stop();
        SyncTranscriptWindowState();
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        _speechCts = null;
        if (_speechService != null)
        {
            _speechService.SpeechRecognized -= OnSpeechRecognized;
            _speechService.StatusReported -= OnSpeechStatusReported;
            _speechService.Dispose();
            _speechService = null;
        }
    }

    private void StartSpeechRecognition(SpeechRecognitionEngine engine)
    {
        StopSpeechRecognition();

        _speechCts = new CancellationTokenSource();
        CancellationToken ct = _speechCts.Token;

        int deviceNumber = AudioInputDeviceHelper.ResolveDeviceIndex(_settings.MicrophoneDeviceName);
        ISpeechRecognitionService service = engine switch
        {
            SpeechRecognitionEngine.Whisper => new WhisperSpeechRecognitionService(deviceNumber),
            SpeechRecognitionEngine.Sherpa => new SherpaSpeechRecognitionService(deviceNumber),
            SpeechRecognitionEngine.GigaAM => new GigaAmSpeechRecognitionService(deviceNumber),
            _ => new VoskSpeechRecognitionService(deviceNumber)
        };

        service.StatusReported += OnSpeechStatusReported;
        service.SpeechRecognized += OnSpeechRecognized;
        _speechService = service;

        _ = Task.Run(async () =>
        {
            try { await service.InitializeAndStartAsync(ct); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _bubbleService.Show(CapriPhrases.VoiceModuleError(ex.Message), "[CAPRI//ERROR]", "FAIL", 4); }
        }, ct);
    }

    public void OpenSettingsWindow()
    {
        if (_activeSettingsWindow != null && _activeSettingsWindow.IsLoaded)
        {
            if (_activeSettingsWindow.WindowState == WindowState.Minimized)
            {
                _activeSettingsWindow.WindowState = WindowState.Normal;
            }
            _activeSettingsWindow.Activate();
            return;
        }

        _activeSettingsWindow = new SettingsWindow(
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
            CheckForUpdatesManualAsync,
            _settings.MicrophoneDeviceName,
            OnMicrophoneChanged,
            _settings.SelectedMonitorDeviceName,
            OnMonitorChanged,
            _settings.EffectsOnSelectedMonitorOnly,
            OnEffectsOnSelectedMonitorOnlyChanged,
            _autoStartService.IsEnabled(),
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
            _settings.IslandsTransparent,
            OnIslandsTransparentChanged,
            _settings.WindowsTransparent,
            OnWindowsTransparentChanged,
            _settings.MusicProvider,
            OnMusicProviderChanged,
            _settings.SelfReminderEnabled,
            _settings.SelfReminderMinMinutes,
            _settings.SelfReminderMaxMinutes,
            OnSelfReminderChanged,
            _prankService,
            _settings.ResourceLimitEnabled,
            OnResourceLimitChanged,
            _settings.Keybinds,
            OnKeybindsChanged,
            () => _hotkeyService.FailedBindIds,
            GetRemainingSelfReminderTime,
            PerformFullUninstall,
            TriggerManualPrank,
            _settings.UsbTriggerVolumeSerial,
            _settings.UsbTriggerDriveLabel,
            _usbTriggerService.GetRemovableDrives,
            OnUsbTriggerSaved,
            PrankOptions.FromSettings(_settings),
            OnPrankOptionsChanged,
            ResetAllSettings);
        _activeSettingsWindow.Closed += (_, _) => _activeSettingsWindow = null;
        _activeSettingsWindow.Show();
        _activeSettingsWindow.Activate();
    }

    private bool OnAutoStartChanged(bool enabled)
    {
        if (_autoStartService.TrySetEnabled(enabled, out string? errorMessage))
        {
            return true;
        }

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
            _settingsService.Save(_settings);

            _soundService.Play(SoundEffect.CmdOk);
            string message = drive != null
                ? CapriPhrases.UsbTriggerSaved(drive.DisplayLabel)
                : CapriPhrases.UsbTriggerDisabled;
            _bubbleService.Show(message, "[USB_TRIGGER]", drive != null ? "ARMED" : "OFF", 4);
            return true;
        }

        _soundService.Play(SoundEffect.CmdError);
        _bubbleService.Show(CapriPhrases.UsbTriggerError(errorMessage), "[SYS::ERROR]", "FAILED", 4);
        return false;
    }

    private void OpenCommandTerminalWindow()
    {
        if (_activeTerminalWindow != null && _activeTerminalWindow.IsLoaded)
        {
            if (_activeTerminalWindow.WindowState == WindowState.Minimized)
            {
                _activeTerminalWindow.WindowState = WindowState.Normal;
            }
            _activeTerminalWindow.Activate();
            return;
        }

        _activeTerminalWindow = new CommandTerminalWindow(ExecuteTerminalCommand, _soundService);
        _activeTerminalWindow.Closed += (_, _) => _activeTerminalWindow = null;
        _activeTerminalWindow.Show();
        _activeTerminalWindow.Activate();
    }

    private bool ExecuteTerminalCommand(string rawCommand)
    {
        _window.ResetIdleTimer();
        ScheduleNextSelfReminder();
        if (_window.IsDeparted)
        {
            _window.ArriveWithLightning();
        }

        string commandToExecute = rawCommand.Trim();
        if (_wakeWordDetector.ProcessInput(commandToExecute, out string? extracted, out _)
            && !string.IsNullOrWhiteSpace(extracted))
        {
            commandToExecute = extracted;
        }

        return _commandDispatcher.Execute(commandToExecute);
    }

    private void WriteToCommandTerminal(string text)
    {
        _dispatcher.Invoke(() =>
        {
            OpenCommandTerminalWindow();
            _activeTerminalWindow?.AppendOutput(text);
        });
    }

    private void OnAutoCheckUpdatesChanged(bool enabled)
    {
        _settings.AutoCheckUpdates = enabled;
        _settingsService.Save(_settings);
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
#if !DEBUG
        if (!UpdateService.ShouldAutoCheck(_settings, DateTime.UtcNow)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            var update = await _updateService.CheckForUpdatesAsync(App.AppVersion, _settings.SkippedUpdateVersion);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _settingsService.Save(_settings);
            if (update != null && _dispatcher.IsAvailable)
            {
                _dispatcher.Invoke(() => NotifyAboutAvailableUpdate(update));
            }
        }
        catch
        {
            // Фоновая проверка при старте не должна мешать работе приложения
        }
#else
        await Task.CompletedTask;
#endif
    }

    private async Task<string> CheckForUpdatesManualAsync()
    {
        try
        {
            var update = await _updateService.CheckForUpdatesAsync(App.AppVersion, _settings.SkippedUpdateVersion, ignoreSkipped: true);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            _settingsService.Save(_settings);
            if (update == null) return CapriPhrases.UpdateLatestVersion;

            _pendingUpdateInfo = update;
            ShowUpdateDialog(update);
            return CapriPhrases.UpdateFound(update.TagName);
        }
        catch
        {
            return CapriPhrases.UpdateCheckFailed;
        }
    }

    private void NotifyAboutAvailableUpdate(UpdateInfo update)
    {
        _pendingUpdateInfo = update;
        (string title, string message) = CapriPhrases.GetUpdateNotification(update.TagName, _rand);
        if (!_trayService.ShowBalloonNotification(title, message))
        {
            ShowUpdateDialog(update);
        }
    }

    private void OpenPendingUpdateDialog()
    {
        if (_pendingUpdateInfo != null && !_isShuttingDown)
        {
            ShowUpdateDialog(_pendingUpdateInfo);
        }
    }

    private void ShowUpdateDialog(UpdateInfo update)
    {
        if (_activeUpdateDialog != null && _activeUpdateDialog.IsLoaded)
        {
            _activeUpdateDialog.Activate();
            return;
        }

        _activeUpdateDialog = new UpdateDialogWindow(
            update,
            _updateService,
            skipped =>
            {
                _settings.SkippedUpdateVersion = skipped;
                _settingsService.Save(_settings);
            },
            beforeShutdown: () =>
            {
                _window.AllowImmediateClose();
                _activeSettingsWindow?.Close();
                _activeTerminalWindow?.Close();
                _trayService.Dispose();
            },
            _soundService);
        _activeUpdateDialog.Closed += (_, _) => _activeUpdateDialog = null;
        _activeUpdateDialog.Show();
        _activeUpdateDialog.Activate();
    }

    public TimeSpan? GetRemainingSelfReminderTime()
    {
        if (!_settings.SelfReminderEnabled || _nextSelfReminderUtc is not { } targetUtc)
            return null;

        TimeSpan remaining = targetUtc - DateTimeOffset.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public void ScheduleNextSelfReminder()
    {
        _selfReminderTimer.Stop();
        if (!_settings.SelfReminderEnabled || _isShuttingDown)
        {
            _nextSelfReminderUtc = null;
            return;
        }

        int minMin = Math.Clamp(_settings.SelfReminderMinMinutes, 1, 180);
        int maxMin = Math.Clamp(_settings.SelfReminderMaxMinutes, minMin, 180);
        int delaySeconds = _rand.Next(minMin * 60, (maxMin * 60) + 1);
        _nextSelfReminderUtc = DateTimeOffset.UtcNow.AddSeconds(delaySeconds);
        _selfReminderTimer.Interval = TimeSpan.FromSeconds(delaySeconds);
        _selfReminderTimer.Start();
    }

    private void SelfReminderTimer_Tick(object? sender, EventArgs e)
    {
        _selfReminderTimer.Stop();
        if (_isShuttingDown || !_settings.SelfReminderEnabled)
        {
            _nextSelfReminderUtc = null;
            return;
        }

        if (_window.IsAnimating || _commandDispatcher.HasPendingSelection || _bubbleService.HasActivePriorityMessage())
        {
            _nextSelfReminderUtc = DateTimeOffset.UtcNow.AddSeconds(10);
            _selfReminderTimer.Interval = TimeSpan.FromSeconds(10);
            _selfReminderTimer.Start();
            return;
        }

        string? monitorDeviceName = GetSelectedMonitor().DeviceName;
        if (_prankService.TryTriggerRandomPrank(monitorDeviceName, out PrankTriggerResult prankResult))
        {
            string prankPhrase = CapriPhrases.GetPrankPhrase(prankResult.Type, _rand);
            _window.ArriveWithLightning(prankPhrase, "[CAPRI//PRANK]", "TRICK", 5);
        }
        else
        {
            string phrase = CapriPhrases.SelfReminderPhrases[_rand.Next(CapriPhrases.SelfReminderPhrases.Length)];
            _window.ArriveWithLightning(phrase, "[CAPRI//REMIND]", "PING", 5);
        }

        ScheduleNextSelfReminder();
    }

    private bool TriggerManualPrank(CapriPrankType prankType)
    {
        if (_isShuttingDown) return false;
        string? monitorDeviceName = GetSelectedMonitor().DeviceName;
        if (!_prankService.TryStartPrank(prankType, monitorDeviceName, out PrankTriggerResult prankResult))
        {
            return false;
        }

        string prankPhrase = CapriPhrases.GetPrankPhrase(prankResult.Type, _rand);
        _window.ArriveWithLightning(prankPhrase, "[CAPRI//PRANK]", "TRICK", 5);
        return true;
    }

    private void OnPrankOptionsChanged(PrankOptions options)
    {
        _settings.PranksEnabled = options.Enabled;
        _settings.PrankMouseInversionEnabled = options.MouseInversionEnabled;
        _settings.PrankScreenFlipEnabled = options.ScreenFlipEnabled;
        _settings.PrankDisableTaskManagerEnabled = options.DisableTaskManagerEnabled;
        _settings.PrankWinlockerEnabled = options.WinlockerEnabled;
        _settings.PrankKeyboardLockEnabled = options.KeyboardLockEnabled;
        _settings.PrankCrashSpotifyEnabled = options.CrashSpotifyEnabled;
        _settings.PrankCrashSteamEnabled = options.CrashSteamEnabled;
        _settings.PrankDisconnectInternetEnabled = options.DisconnectInternetEnabled;
        _settings.PrankMuteSoundEnabled = options.MuteSoundEnabled;
        _settings.PrankCrashDiscordEnabled = options.CrashDiscordEnabled;
        _settings.PrankCrashBrowserEnabled = options.CrashBrowserEnabled;
        _settings.PrankFakeSystemErrorsEnabled = options.FakeSystemErrorsEnabled;
        _settings.PrankMouseLockEnabled = options.MouseLockEnabled;
        _settings.PrankBrowserSearchEnabled = options.BrowserSearchEnabled;
        _settings.PrankKeyboardLayoutEnabled = options.KeyboardLayoutEnabled;
        _prankService.SetOptions(options);
        _settingsService.Save(_settings);
    }

    private void OnWinlockerRequested(string? monitorDeviceName, string secretPassword)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;

            CloseAllWinlockerWindows();

            var monitors = DisplayMonitorHelper.GetMonitors();
            var selectedMonitor = DisplayMonitorHelper.ResolveMonitor(
                monitorDeviceName ?? _settings.SelectedMonitorDeviceName,
                monitors);

            IReadOnlyList<DisplayMonitorInfo> targets = _settings.EffectsOnSelectedMonitorOnly || monitors.Count == 0
                ? [selectedMonitor]
                : monitors;

            WinlockerOverlayWindow? primaryWindow = null;
            for (int i = 0; i < targets.Count; i++)
            {
                DisplayMonitorInfo m = targets[i];
                bool isPrimaryCard = targets.Count == 1
                    || string.Equals(m.DeviceName, selectedMonitor.DeviceName, StringComparison.OrdinalIgnoreCase);

                var window = new WinlockerOverlayWindow(
                    m.BoundsDip,
                    secretPassword,
                    _soundService,
                    m.BoundsPx,
                    isBlackoutOnly: !isPrimaryCard);

                window.Closed += (_, _) =>
                {
                    if (_activeWinlockerWindows.Remove(window))
                    {
                        CloseAllWinlockerWindows();
                        _prankService.RestoreWinlocker();
                    }
                };

                _activeWinlockerWindows.Add(window);
                if (isPrimaryCard && primaryWindow == null)
                {
                    primaryWindow = window;
                }
                else
                {
                    window.Show();
                }
            }

            primaryWindow?.Show();
        });
    }

    private void OnWinlockerCloseRequested()
    {
        _dispatcher.BeginInvoke(CloseAllWinlockerWindows);
    }

    private void CloseAllWinlockerWindows()
    {
        if (_activeWinlockerWindows.Count == 0) return;
        var copy = _activeWinlockerWindows.ToArray();
        _activeWinlockerWindows.Clear();
        foreach (var w in copy)
        {
            w.ForceClose();
        }
    }

    private void ExecutePowerWithAnimation(SystemPowerAction action, Action performPowerOperation)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown || _activePowerOverlayWindow != null) return;

            Rect bounds = GetGlitchTargetBounds() ?? new Rect(
                SystemParameters.VirtualScreenLeft,
                SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth,
                SystemParameters.VirtualScreenHeight);

            var overlay = new PowerTransitionOverlayWindow(bounds, action, _soundService, performPowerOperation);
            overlay.Closed += (_, _) =>
            {
                if (ReferenceEquals(_activePowerOverlayWindow, overlay))
                {
                    _activePowerOverlayWindow = null;
                }
            };
            _activePowerOverlayWindow = overlay;
            overlay.Show();
        });
    }

    private void OnScaleChanged(double scalePercent)
    {
        _settings.ScalePercent = scalePercent;
        _window.ApplyScale(scalePercent);
        _settingsService.Save(_settings);
        _window.ResetIdleTimer();
    }

    private void OnTimeoutChanged(int timeoutSeconds)
    {
        _settings.IdleTimeoutSeconds = timeoutSeconds;
        _settingsService.Save(_settings);
        _window.ResetIdleTimer();
    }

    private void OnSelfReminderChanged(bool enabled, int minMinutes, int maxMinutes)
    {
        int clampedMin = Math.Clamp(minMinutes, 1, 180);
        int clampedMax = Math.Clamp(maxMinutes, clampedMin, 180);
        _settings.SelfReminderEnabled = enabled;
        _settings.SelfReminderMinMinutes = clampedMin;
        _settings.SelfReminderMaxMinutes = clampedMax;
        _settingsService.Save(_settings);
        ScheduleNextSelfReminder();
    }

    private void OnGlitchLevelChanged(ScreenGlitchLevel glitchLevel)
    {
        _settings.ScreenGlitchLevel = glitchLevel;
        _settingsService.Save(_settings);
        if (!_settings.ResourceLimitEnabled)
        {
            _screenGlitchService.SetLevel(glitchLevel);
        }
    }

    private void OnSpeechEngineChanged(SpeechRecognitionEngine engine)
    {
        if (_settings.SpeechEngine == engine) return;
        _settings.SpeechEngine = engine;
        _settingsService.Save(_settings);
        if (!_settings.ResourceLimitEnabled)
        {
            StartSpeechRecognition(engine);
        }
        _ = RefreshMediaStateAsync();
    }

    private void OnMicrophoneChanged(string? deviceName)
    {
        if (string.Equals(_settings.MicrophoneDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.MicrophoneDeviceName = deviceName;
        _settingsService.Save(_settings);
        if (!_settings.ResourceLimitEnabled)
        {
            StartSpeechRecognition(_settings.SpeechEngine);
        }
    }

    private void OnMonitorChanged(string? deviceName)
    {
        if (string.Equals(_settings.SelectedMonitorDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.SelectedMonitorDeviceName = deviceName;
        _settingsService.Save(_settings);
        Rect? targetBounds = GetGlitchTargetBounds();
        _screenGlitchService.SetTargetMonitorBounds(ToScreenBounds(targetBounds));
        _window.SyncTrailOverlayBounds(targetBounds);
        _musicIslandWindow?.UpdatePosition(_settings.SelectedMonitorDeviceName);
        _batteryIslandWindow?.UpdatePosition(_settings.SelectedMonitorDeviceName);
        _window.MoveToMonitorCenter(GetSelectedMonitor());
    }

    private void OnEffectsOnSelectedMonitorOnlyChanged(bool onlySelected)
    {
        _settings.EffectsOnSelectedMonitorOnly = onlySelected;
        _settingsService.Save(_settings);
        Rect? targetBounds = GetGlitchTargetBounds();
        _screenGlitchService.SetTargetMonitorBounds(ToScreenBounds(targetBounds));
        _window.SyncTrailOverlayBounds(targetBounds);
    }

    public DisplayMonitorInfo GetSelectedMonitor() =>
        DisplayMonitorHelper.ResolveMonitor(_settings.SelectedMonitorDeviceName);

    public Rect? GetGlitchTargetBounds() =>
        _settings.EffectsOnSelectedMonitorOnly ? GetSelectedMonitor().BoundsDip : null;

    private static ScreenBounds? ToScreenBounds(Rect? rect) =>
        rect.HasValue ? ScreenBounds.FromWpfRect(rect.Value) : null;

    private void OnSoundSettingsChanged(bool enabled, double volume)
    {
        _settings.SoundEnabled = enabled;
        _settings.SoundVolume = volume;
        _soundService.IsEnabled = enabled;
        _soundService.Volume = volume;
        _settingsService.Save(_settings);
    }

    private void OnDiscordRpcChanged(bool enabled)
    {
        _settings.DiscordRpcEnabled = enabled;
        _settingsService.Save(_settings);
        _discordRpcService.SetEnabled(enabled);
        UpdateMediaPollingState();
    }

    private void OnMusicIslandChanged(bool enabled)
    {
        _settings.MusicIslandEnabled = enabled;
        _settingsService.Save(_settings);
        if (!enabled)
        {
            _musicIslandWindow?.HideIsland();
        }
        UpdateMediaPollingState();
    }

    private void OnMusicProviderChanged(MusicProvider provider)
    {
        _settings.MusicProvider = provider;
        _musicService.Provider = provider;
        _settingsService.Save(_settings);
        if (_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled)
        {
            _ = RefreshMediaStateAsync();
        }
    }

    private void OnBatteryIslandChanged(bool enabled, int thresholdPercent)
    {
        _settings.BatteryIslandEnabled = enabled;
        _settings.BatteryLowThresholdPercent = thresholdPercent;
        _settingsService.Save(_settings);
        if (!enabled)
        {
            _batteryIslandWindow?.HideIsland();
        }
        UpdateBatteryPollingState();
    }

    private void OnIslandsTransparentChanged(bool transparent)
    {
        _settings.IslandsTransparent = transparent;
        _settingsService.Save(_settings);
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void OnWindowsTransparentChanged(bool transparent)
    {
        _settings.WindowsTransparent = transparent;
        _settingsService.Save(_settings);
        App.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void UpdateBatteryPollingState()
    {
        if (_settings.BatteryIslandEnabled)
        {
            if (!_batteryPollTimer.IsEnabled) _batteryPollTimer.Start();
            _ = RefreshBatteryStateAsync();
        }
        else
        {
            _batteryPollTimer.Stop();
        }
    }

    private async Task RefreshBatteryStateAsync()
    {
        if (_isBatteryPollInFlight || !_settings.BatteryIslandEnabled) return;
        _isBatteryPollInFlight = true;
        try
        {
            var devices = await _batteryService.GetConnectedDevicesAsync(_settings.BatteryLowThresholdPercent);
            if (_settings.BatteryIslandEnabled)
            {
                _batteryIslandWindow?.UpdateDevices(devices, _settings.SelectedMonitorDeviceName);
            }
            else
            {
                _batteryIslandWindow?.HideIsland();
            }
        }
        finally
        {
            _isBatteryPollInFlight = false;
        }
    }

    private void UpdateMediaPollingState()
    {
        if (_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled)
        {
            if (!_mediaPollTimer.IsEnabled) _mediaPollTimer.Start();
            _ = RefreshMediaStateAsync();
        }
        else
        {
            _mediaPollTimer.Stop();
        }
    }

    private void OnDiscordOptionsChanged(DiscordPresenceOptions options)
    {
        _settings.DiscordShowTrack = options.ShowTrack;
        _settings.DiscordShowTimestamps = options.ShowTimestamps;
        _settings.DiscordShowSpeechEngine = options.ShowSpeechEngine;
        _settings.DiscordShowVersion = options.ShowVersion;
        _settings.DiscordShowDownloadButton = options.ShowDownloadButton;
        _settings.DiscordShowAssets = options.ShowAssets;
        _settingsService.Save(_settings);

        if (_settings.DiscordRpcEnabled)
        {
            _ = RefreshMediaStateAsync();
        }
    }

    private async Task RefreshMediaStateAsync()
    {
        if (_isMediaPollInFlight || (!_settings.DiscordRpcEnabled && !_settings.MusicIslandEnabled)) return;
        _isMediaPollInFlight = true;
        try
        {
            MusicTrackInfo? track = await _musicService.GetCurrentTrackAsync();
            if (_settings.DiscordRpcEnabled)
            {
                _discordRpcService.UpdatePresence(
                    track,
                    _settings.SpeechEngine,
                    App.AppVersion,
                    DiscordPresenceOptions.FromSettings(_settings));
            }

            if (_settings.MusicIslandEnabled)
            {
                _musicIslandWindow?.UpdateTrack(track, _settings.SelectedMonitorDeviceName);
            }
            else
            {
                _musicIslandWindow?.HideIsland();
            }
        }
        finally
        {
            _isMediaPollInFlight = false;
        }
    }

    private void OnResourceLimitChanged(bool enabled)
    {
        if (_settings.ResourceLimitEnabled == enabled) return;
        _settings.ResourceLimitEnabled = enabled;
        _settingsService.Save(_settings);
        ApplyResourceLimit(enabled, isInitialStartup: false);
    }

    private void ApplyResourceLimit(bool enabled, bool isInitialStartup)
    {
        _resourceLimiter.Apply(enabled);
        _window.SetLowResourceMode(enabled);
        WindowAnimationHelper.IsLowResourceMode = enabled;
        _screenGlitchService.SetLevel(enabled ? ScreenGlitchLevel.Off : _settings.ScreenGlitchLevel);
        UpdatePollIntervals();

        if (enabled)
        {
            StopSpeechRecognition();
        }
        else if (!isInitialStartup)
        {
            StartSpeechRecognition(_settings.SpeechEngine);
        }
    }

    private void CheckFullscreenAppState()
    {
        if (_disposed || _isShuttingDown) return;
        bool active = FullscreenAppDetector.IsFullscreenAppActive();
        if (active == _isFullscreenAppActive) return;

        _isFullscreenAppActive = active;
        WindowAnimationHelper.IsFullscreenSuppressed = active;
        _screenGlitchService.SetSuppressed(active);
        _window.SetEffectsSuppressed(active);
        UpdatePollIntervals();
    }

    private void UpdatePollIntervals()
    {
        bool limit = _settings.ResourceLimitEnabled;
        _mediaPollTimer.Interval = TimeSpan.FromSeconds(limit ? 5 : (_isFullscreenAppActive ? 3 : 1));
        _batteryPollTimer.Interval = TimeSpan.FromSeconds(limit ? 120 : (_isFullscreenAppActive ? 60 : 30));
    }

    private void OnKeybindsChanged(List<SettingKeybind> keybinds)
    {
        _settings.Keybinds = keybinds;
        _settingsService.Save(_settings);
        _hotkeyService.SyncHotkeys(_settings.Keybinds);
    }

    private void OnHotkeyPressed(SettingKeybind bind)
    {
        if (_isShuttingDown) return;
        bool newValue = ToggleSettingByBind(bind.Setting);
        _activeSettingsWindow?.SyncToggleStates(_settings);
        _soundService.Play(SoundEffect.UiClick);
        string stateText = newValue ? "ВКЛ" : "ВЫКЛ";
        _bubbleService.Show($"{KeybindFormatter.GetSettingLabel(bind.Setting)}: {stateText}", "[SYS//BIND]", stateText, 2);
    }

    private bool ToggleSettingByBind(BindableSetting setting)
    {
        switch (setting)
        {
            case BindableSetting.ResourceLimit:
                OnResourceLimitChanged(!_settings.ResourceLimitEnabled);
                return _settings.ResourceLimitEnabled;
            case BindableSetting.SoundEnabled:
                OnSoundSettingsChanged(!_settings.SoundEnabled, _settings.SoundVolume);
                return _settings.SoundEnabled;
            case BindableSetting.DiscordRpc:
                OnDiscordRpcChanged(!_settings.DiscordRpcEnabled);
                return _settings.DiscordRpcEnabled;
            case BindableSetting.MusicIsland:
                OnMusicIslandChanged(!_settings.MusicIslandEnabled);
                return _settings.MusicIslandEnabled;
            case BindableSetting.BatteryIsland:
                OnBatteryIslandChanged(!_settings.BatteryIslandEnabled, _settings.BatteryLowThresholdPercent);
                return _settings.BatteryIslandEnabled;
            case BindableSetting.SelfReminder:
                OnSelfReminderChanged(!_settings.SelfReminderEnabled, _settings.SelfReminderMinMinutes, _settings.SelfReminderMaxMinutes);
                return _settings.SelfReminderEnabled;
            case BindableSetting.IslandsTransparent:
                OnIslandsTransparentChanged(!_settings.IslandsTransparent);
                return _settings.IslandsTransparent;
            case BindableSetting.WindowsTransparent:
                OnWindowsTransparentChanged(!_settings.WindowsTransparent);
                return _settings.WindowsTransparent;
            case BindableSetting.EffectsOnSelectedMonitorOnly:
                OnEffectsOnSelectedMonitorOnlyChanged(!_settings.EffectsOnSelectedMonitorOnly);
                return _settings.EffectsOnSelectedMonitorOnly;
            case BindableSetting.AutoCheckUpdates:
                OnAutoCheckUpdatesChanged(!_settings.AutoCheckUpdates);
                return _settings.AutoCheckUpdates;
            default:
                return false;
        }
    }

    public AppSettings ResetAllSettings()
    {
        AppSettings defaults = _settingsService.Reset();
        _settings.SkippedUpdateVersion = null;
        _settings.LastUpdateCheckUtc = null;
        _settings.UsbTriggerVolumeSerial = null;
        _settings.UsbTriggerDriveLabel = null;
        _usbTriggerService.TryConfigure(null, out _);
        _autoStartService.TrySetEnabled(false, out _);

        OnScaleChanged(defaults.ScalePercent);
        OnTimeoutChanged(defaults.IdleTimeoutSeconds);
        OnSelfReminderChanged(defaults.SelfReminderEnabled, defaults.SelfReminderMinMinutes, defaults.SelfReminderMaxMinutes);
        OnGlitchLevelChanged(defaults.ScreenGlitchLevel);
        OnResourceLimitChanged(defaults.ResourceLimitEnabled);
        OnSpeechEngineChanged(defaults.SpeechEngine);
        OnMicrophoneChanged(defaults.MicrophoneDeviceName);
        OnMonitorChanged(defaults.SelectedMonitorDeviceName);
        OnEffectsOnSelectedMonitorOnlyChanged(defaults.EffectsOnSelectedMonitorOnly);
        OnSoundSettingsChanged(defaults.SoundEnabled, defaults.SoundVolume);
        OnDiscordRpcChanged(defaults.DiscordRpcEnabled);
        OnDiscordOptionsChanged(DiscordPresenceOptions.FromSettings(defaults));
        OnMusicIslandChanged(defaults.MusicIslandEnabled);
        OnMusicProviderChanged(defaults.MusicProvider);
        OnBatteryIslandChanged(defaults.BatteryIslandEnabled, defaults.BatteryLowThresholdPercent);
        OnIslandsTransparentChanged(defaults.IslandsTransparent);
        OnWindowsTransparentChanged(defaults.WindowsTransparent);
        OnAutoCheckUpdatesChanged(defaults.AutoCheckUpdates);
        OnPrankOptionsChanged(PrankOptions.FromSettings(defaults));
        OnKeybindsChanged([]);

        _settingsService.Save(_settings);
        _bubbleService.Show("Все настройки сброшены к значениям по умолчанию.", "[SYS//RESET]", "DONE", 3);
        return _settings;
    }

    public void PerformFullUninstall()
    {
        PrepareForShutdown();
        _fullscreenCheckTimer.Stop();
        _mediaPollTimer.Stop();
        _batteryPollTimer.Stop();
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

        _uninstallService.ExecuteUninstall(
            restoreSystemState: _prankService.RestoreAll,
            removeAutoStart: () =>
            {
                _autoStartService.TrySetEnabled(false, out _);
                _usbTriggerService.TryConfigure(null, out _);
            });

        Application.Current.Shutdown();
    }

    public void PrepareForShutdown()
    {
        _isShuttingDown = true;
        _nextSelfReminderUtc = null;
        _selfReminderTimer.Stop();
        _usbWatchTimer.Stop();
        _transcriptHideTimer.Stop();
        _prankService.RestoreAll();
        _activeSettingsWindow?.Close();
        _activeTerminalWindow?.Close();
        _activeUpdateDialog?.Close();
        _activePowerOverlayWindow?.Close();
        _musicIslandWindow?.Close();
        _batteryIslandWindow?.Close();
        _transcriptWindow?.Close();
        _transcriptWindow = null;
        _bubbleService.Close();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _isShuttingDown = true;
        _activeUpdateDialog?.Close();
        _activePowerOverlayWindow?.Close();
        _musicIslandWindow?.Close();
        _batteryIslandWindow?.Close();
        _selfReminderTimer.Stop();
        _fullscreenCheckTimer.Stop();
        _usbWatchTimer.Stop();
        _mediaPollTimer.Stop();
        _batteryPollTimer.Stop();
        _transcriptHideTimer.Stop();
        _prankService.Dispose();

        var speechService = _speechService;
        _speechService = null;
        if (speechService != null)
        {
            speechService.SpeechRecognized -= OnSpeechRecognized;
            speechService.StatusReported -= OnSpeechStatusReported;
            _ = Task.Run(() =>
            {
                try { speechService.Dispose(); } catch { }
            });
        }

        _discordRpcService.Dispose();
        _hotkeyService.Dispose();
        _screenGlitchService.Dispose();
        _trayService.Dispose();
        _soundService.Dispose();
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        _speechCts = null;
        _transcriptWindow?.Close();
        _transcriptWindow = null;
        _bubbleService.Close();
        GC.SuppressFinalize(this);
    }
}
