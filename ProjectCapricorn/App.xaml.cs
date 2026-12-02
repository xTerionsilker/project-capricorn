using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
[SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "_singleInstanceGuard is disposed in OnExit.")]
public partial class App : Application
{
    private static readonly SolidColorBrush OpaqueWindowBrush = CreateFrozenBrush(0xFF, 0x04, 0x00, 0x14);
    private static readonly SolidColorBrush TransparentWindowBrush = CreateFrozenBrush(0xA6, 0x04, 0x00, 0x14);
    private static readonly SolidColorBrush OpaquePanelBrush = CreateFrozenBrush(0xFF, 0x08, 0x02, 0x20);
    private static readonly SolidColorBrush TransparentPanelBrush = CreateFrozenBrush(0x8C, 0x08, 0x02, 0x20);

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
        var services = new AppCoordinatorServices(
            new SettingsService(),
            soundPlayer,
            bubblePresenter,
            new MusicMediaService(),
            new UpdateService(),
            new RegistryAuditService(),
            new TempCleanupService(),
            new SystemVolumeService(),
            new SystemPowerService(),
            new ProgramLauncherService(),
            new ProcessKillerService(),
            new BrowserCleanupService(),
            new ScreenGlitchService(dispatcher, () => new Views.ScreenGlitchOverlayWindow()),
            new Views.WpfHudWindowHost(),
            new SpeechRecognitionFactory(),
            new AutoStartService(),
            new UsbTriggerService(),
            trayService,
            new DiscordRichPresenceService(),
            new DeviceBatteryService(),
            new CapriPrankService(),
            new ResourceLimiterService(),
            new UninstallService(),
            hotkeyService,
            AppVersion);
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
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _singleInstanceGuard.Dispose();
        base.OnExit(e);
    }

    public static void ApplyTransparency(bool islandsTransparent, bool windowsTransparent)
    {
        if (Current is null) return;

        Current.Resources["IslandBackgroundBrush"] = islandsTransparent ? TransparentWindowBrush : OpaqueWindowBrush;
        Current.Resources["HudWindowBackgroundBrush"] = windowsTransparent ? TransparentWindowBrush : OpaqueWindowBrush;
        Current.Resources["HudPanelBackgroundBrush"] = windowsTransparent ? TransparentPanelBrush : OpaquePanelBrush;
    }

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static string GetAppVersion()
    {
        var raw = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return "1.6.0-release";
        }

        int plusIndex = raw.IndexOf('+');
        return plusIndex >= 0 ? raw[..plusIndex] : raw;
    }
}

