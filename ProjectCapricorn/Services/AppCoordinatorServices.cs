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
    IScreenGlitchService ScreenGlitchService);
