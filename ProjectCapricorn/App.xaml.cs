using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "_singleInstanceGuard is disposed in OnExit.")]
public partial class App : Application
{
    private readonly SingleInstanceGuard _singleInstanceGuard = new();

    public static string AppVersion { get; } = GetAppVersion();

    protected override void OnStartup(StartupEventArgs e)
    {
        if (!_singleInstanceGuard.TryAcquire())
        {
            _singleInstanceGuard.SignalExistingInstance();
            Shutdown(0);
            return;
        }

        base.OnStartup(e);

        bool launchedViaUsb = UsbTriggerService.TryParseUsbTriggerArgs(e.Args, out string? usbTriggerSerial);
        _singleInstanceGuard.StartListening(() =>
        {
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(() =>
            {
                if (MainWindow is MainWindow activeWindow && activeWindow.IsLoaded)
                {
                    activeWindow.ArriveWithLightning(
                        ProjectCapricorn.Constants.CapriPhrases.DuplicateInstance,
                        "[SYS//INSTANCE]",
                        "ACTIVE",
                        3);
                }
            });
        });

        var dispatcher = new WpfUiDispatcher(Dispatcher);
        var soundPlayer = new SoundService(relativePath =>
        {
            var uri = new Uri($"pack://application:,,,/{relativePath}", UriKind.Absolute);
            return GetResourceStream(uri)?.Stream;
        });
        var bubblePresenter = new SpeechBubbleService(soundPlayer, dispatcher, () =>
        {
            var bubbleWindow = new Views.SpeechBubbleWindow();
            if (Current?.MainWindow != null)
            {
                bubbleWindow.Owner = Current.MainWindow;
            }
            return bubbleWindow;
        });
        var trayService = new TrayIconService();
        var hotkeyService = new GlobalHotkeyService();
        var settingsService = new SettingsService();
        var focusModeService = new FocusModeService(settingsService);
        var elevationHelper = new ElevationHelper();
        var services = new AppCoordinatorServices(
            settingsService,
            soundPlayer,
            bubblePresenter,
            new MusicMediaService(),
            new UpdateService(elevationHelper),
            new RegistryAuditService(),
            new TempCleanupService(),
            new SystemVolumeService(),
            new SystemPowerService(),
            new ProgramLauncherService(),
            new ProcessKillerService(),
            new BrowserCleanupService(),
            new YouTubeService(),
            new ScreenGlitchService(dispatcher, () => new Views.ScreenGlitchOverlayWindow()),
            new Views.WpfHudWindowHost(),
            new SpeechRecognitionFactory(),
            new AutoStartService(elevationHelper: elevationHelper),
            new UsbTriggerService(elevationHelper: elevationHelper),
            trayService,
            new DiscordRichPresenceService(),
            new DeviceBatteryService(),
            new ResourceLimiterService(),
            new UninstallService(elevationHelper),
            hotkeyService,
            focusModeService,
            new PerformanceService(),
            new ExternalUrlOpenerService(),
            AppVersion,
            new DefenderExclusionService(elevationHelper));
        var mainWindow = new MainWindow(
            view => new AppCoordinator(view, dispatcher, services, launchedViaUsb, usbTriggerSerial),
            launchedViaUsb);
        mainWindow.SourceInitialized += (_, _) =>
        {
            trayService.Initialize(mainWindow);
            hotkeyService.Attach(mainWindow);
        };
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceGuard.Dispose();
        base.OnExit(e);
    }

    public static void ApplyTransparency(bool islandsTransparent, bool windowsTransparent)
    {
        if (Current is null) return;

        Current.Resources["IslandBackgroundBrush"] = islandsTransparent ? CapriPalette.TransparentWindowBg : CapriPalette.OpaqueWindowBg;
        Current.Resources["HudWindowBackgroundBrush"] = windowsTransparent ? CapriPalette.TransparentWindowBg : CapriPalette.OpaqueWindowBg;
        Current.Resources["HudPanelBackgroundBrush"] = windowsTransparent ? CapriPalette.TransparentPanelBg : CapriPalette.OpaquePanelBg;
    }

    private static string GetAppVersion()
    {
        var raw = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return "2.2.0-release";
        }

        int plusIndex = raw.IndexOf('+');
        return plusIndex >= 0 ? raw[..plusIndex] : raw;
    }
}

