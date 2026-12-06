namespace ProjectCapricorn.Services;

/// <summary>
/// Набор инфраструктурных и прикладных зависимостей, собираемых в Composition Root (App.xaml.cs).
/// </summary>
public sealed record AppCoordinatorServices(
    ISettingsService SettingsService,
    ISoundPlayer SoundPlayer,
    ISpeechBubblePresenter BubblePresenter,
    IMusicMediaService MusicService,
    IUpdateService UpdateService,
    IRegistryAuditService RegistryAudit,
    ITempCleanupService TempCleanup,
    ISystemVolumeService VolumeService,
    ISystemPowerService PowerService,
    IProgramLauncherService ProgramLauncher,
    IProcessKillerService ProcessKiller,
    IBrowserCleanupService BrowserCleanup,
    IYouTubeService YouTubeService,
    IScreenGlitchService ScreenGlitchService,
    IHudWindowHost WindowHost,
    ISpeechRecognitionFactory SpeechFactory,
    IAutoStartService AutoStart,
    IUsbTriggerService UsbTrigger,
    ITrayIconService TrayIcon,
    IDiscordRichPresenceService DiscordRpc,
    IDeviceBatteryService DeviceBattery,
    ICapriPrankService PrankService,
    IResourceLimiterService ResourceLimiter,
    IUninstallService UninstallService,
    IGlobalHotkeyService HotkeyService,
    IFocusModeService FocusMode,
    IPerformanceService Performance,
    ISpeechOutput SpeechOutput,
    string AppVersion);
