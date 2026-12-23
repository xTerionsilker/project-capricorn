using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace RenderHarness;

internal sealed class FakeSound : ISoundPlayer
{
    public bool IsEnabled { get; set; } = true;
    public double Volume { get; set; } = 0.3;
    public void Play(SoundEffect effect) { }
    public void Dispose() { }
}

internal sealed class FakeUrlOpener : IExternalUrlOpenerService
{
    public void Open(string url) { }
}

internal sealed class FakeUpdateService : IUpdateService
{
    public IReadOnlyList<ReleaseHistoryItem> Releases { get; set; } = [];
    public Exception? ReleaseError { get; set; }

    public Task<UpdateInfo?> CheckForUpdatesAsync(string currentVersion, string? skippedVersion = null, bool ignoreSkipped = false, CancellationToken ct = default)
        => Task.FromResult<UpdateInfo?>(null);

    public Task<IReadOnlyList<ReleaseHistoryItem>> GetReleaseHistoryAsync(string? currentVersion = null, CancellationToken ct = default)
        => ReleaseError != null
            ? Task.FromException<IReadOnlyList<ReleaseHistoryItem>>(ReleaseError)
            : Task.FromResult(Releases);

    public Task<string> DownloadUpdateAsync(UpdateInfo update, IProgress<double>? progress = null, CancellationToken ct = default)
        => Task.FromException<string>(new InvalidOperationException("simulated"));

    public Task PrepareUpdateAsync(string zipPath, CancellationToken ct = default) => Task.CompletedTask;
    public void ApplyUpdateAndRestart(string zipPath, Action? beforeShutdown = null, Action? shutdownApp = null) { }
}

internal sealed class FakeDefenderExclusion : IDefenderExclusionService
{
    public string AppFolderPath => @"C:\Apps\ProjectCapricorn";
    public bool TryAddExclusion(string folderPath, out string? errorMessage) { errorMessage = null; return true; }
    public bool TryRemoveExclusion(string folderPath, out string? errorMessage) { errorMessage = null; return true; }
}

internal sealed class FakeMusic : IMusicMediaService
{
    public event Action? TrackChanged { add { } remove { } }
    public MusicProvider Provider { get; set; } = MusicProvider.Spotify;
    public void Play() { }
    public void Pause() { }
    public void NextTrack() { }
    public void PreviousTrack() { }
    public bool SearchAndPlay(string query) => false;
    public Task<MusicTrackInfo?> GetCurrentTrackAsync() => Task.FromResult<MusicTrackInfo?>(null);
}

internal sealed class FakeGlitch : IScreenGlitchService
{
    public void SetTargetMonitorBounds(ScreenBounds? bounds) { }
    public void SetSuppressed(bool suppressed) { }
    public void SetFocusModeActive(bool active) { }
    public void SetLevel(ScreenGlitchLevel level) { }
    public void TriggerBurst(ScreenGlitchLevel burstLevel, int durationMs, Point? originDip = null, double radiusDip = 0) { }
    public void Dispose() { }
}

internal sealed class FakeBubble : ISpeechBubblePresenter
{
    public Func<(double Left, double Top, double Width, double Height)>? PositionProvider { get; set; }
    public bool HasActivePriorityMessage(DateTimeOffset? nowUtc = null) => false;
    public void Show(string message, string? header = null, string? status = null, int displaySeconds = 4, SpeechBubblePriority priority = SpeechBubblePriority.Command) { }
    public void UpdatePosition(double left, double top, double width, double height) { }
    public void Close() { }
}

internal sealed class FakeCoordinator : IHudCoordinator
{
    public AppSettings Settings { get; } = new();
    public ISoundPlayer Sound { get; } = new FakeSound();
    public ISpeechBubblePresenter Bubble { get; } = new FakeBubble();
    public IScreenGlitchService ScreenGlitch { get; } = new FakeGlitch();
    public bool HasPendingSelection => false;
    public void Initialize() { }
    public void ShowFirstRunIntrusion() { }
    public Task CheckUsbDrivePresenceAsync() => Task.CompletedTask;
    public DisplayMonitorInfo GetSelectedMonitor() =>
        new(@"\\.\DISPLAY1", "DISPLAY1 1920x1080", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), true);
    public ScreenBounds? GetGlitchTargetBounds() => new ScreenBounds(0, 0, 1920, 1040);
    public void ResetWakeWord() { }
    public void PrepareForShutdown() { }
    public void ScheduleNextSelfReminder() { }
    public void OpenSettingsWindow() { }
    public void SetCharacterOnScreen(bool isOnScreen) { }
    public void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight) { }
    public void Dispose() { }
}

internal static partial class Program
{
    private static string _outDir = "";
    private static readonly List<string> Log = [];
    private static readonly FakeSound Sound = new();
    private static readonly FakeUrlOpener UrlOpener = new();
    private static int _failures;

    private static (string Name, Action Body)[] BuildScenarios() =>
    [
        ("settings-tab1", () => SettingsDefaultTab(0, "settings-tab1")),
        ("settings-tab2", () => SettingsDefaultTab(1, "settings-tab2")),
        ("settings-tab2-bottom", () => SettingsDefaultTab(1, "settings-tab2-bottom", scrollToBottom: true)),
        ("settings-tab3", () => SettingsDefaultTab(2, "settings-tab3")),
        ("settings-tab4", () => SettingsDefaultTab(3, "settings-tab4")),
        ("settings-tab5", () => SettingsDefaultTab(4, "settings-tab5")),
        ("settings-tab5-bottom", () => SettingsDefaultTab(4, "settings-tab5-bottom", scrollToBottom: true)),
        ("settings-tab6", () => SettingsDefaultTab(5, "settings-tab6")),
        ("settings-tab7", () => SettingsDefaultTab(6, "settings-tab7")),
        ("settings-tab8", () => SettingsDefaultTab(7, "settings-tab8")),
        ("settings-tab8-bottom", () => SettingsDefaultTab(7, "settings-tab8-bottom", scrollToBottom: true)),
        ("reminder-alert", ReminderAlertReminderScenario),
        ("reminder-alert-calendar-long", ReminderAlertCalendarLongScenario),
        ("settings-edge-tab1", EdgeTab1),
        ("settings-edge-tab2", EdgeTab2),
        ("settings-edge-tab3", EdgeTab3),
        ("settings-edge-tab4", EdgeTab4),
        ("settings-edge-tab5", EdgeTab5),
        ("settings-edge-tab6", EdgeTab6),
        ("settings-edge-tab6-bottom", EdgeTab6Bottom),
        ("settings-edge-tab7", EdgeTab7),
        ("verify-autostart-fail", VerifyAutoStartFail),
        ("verify-preset-flow", VerifyPresetFlow),
        ("verify-bind-delete", VerifyBindDelete),
        ("help-commands", HelpCommands),
        ("help-versions", HelpVersions),
        ("help-versions-empty", HelpVersionsEmpty),
        ("help-versions-error", HelpVersionsError),
        ("terminal", TerminalDefault),
        ("terminal-help", TerminalHelp),
        ("terminal-long", TerminalLong),
        ("update-normal", UpdateNormal),
        ("update-long", UpdateLong),
        ("update-downloading", UpdateDownloading),
        ("update-status-decoding", UpdateStatusDecoding),
        ("bubble-short", BubbleShort),
        ("bubble-long", BubbleLong),
        ("bubble-decoding", BubbleDecoding),
        ("transcript-idle", TranscriptIdle),
        ("transcript-short", TranscriptShort),
        ("transcript-new-tail", TranscriptNewTail),
        ("transcript-long", TranscriptLong),
        ("music-playing", MusicPlaying),
        ("music-paused-long", MusicPausedLong),
        ("performance-normal", PerformanceNormal),
        ("performance-overheated", PerformanceOverheated),
        ("performance-gpu-null", PerformanceGpuNull),
        ("battery-empty", BatteryEmpty),
        ("battery-typical", BatteryTypical),
        ("battery-many-long", BatteryManyLong),
        ("power-shutdown", PowerShutdown),
        ("power-lock", PowerLock),
        ("first-run-intrusion", FirstRunIntrusionScenario),
        ("screen-glitch", ScreenGlitchScenario),
        ("glitch-trail", GlitchTrailScenario),
        ("lightning", LightningScenario),
        ("capri-depart-arrive", DepartArriveScenario),
        ("main-window", MainWindowScenario),
        ("verify-perch-monitors", VerifyPerchMonitors),
        ("perch-window", () => PerchScenario("perch-window")),
        ("perch-taskbar-top", () => PerchScenario("perch-taskbar-top")),
        ("perch-taskbar-bottom", () => PerchScenario("perch-taskbar-bottom")),
        ("perch-taskbar-left", () => PerchScenario("perch-taskbar-left")),
        ("perch-taskbar-right", () => PerchScenario("perch-taskbar-right")),
        ("perch-pose-shift", () => PerchScenario("perch-pose-shift")),
        ("perch-slip-return", () => PerchScenario("perch-slip-return")),
        ("capri-sway", CapriSwayScenario),
        ("seam-open", SeamOpenFrames),
        ("seam-close", SeamCloseFrames),
        ("island-boot", IslandBootFrames),
        ("island-shutdown", IslandShutdownFrames),
        ("window-glitch", WindowGlitchFrames),
        ("island-hover-tick", IslandHoverTick),
        ("suppressed-open", SuppressedOpen),
    ];

    private const string Usage = """
        RenderHarness — рендер окон Project Capricorn в PNG (RenderTargetBitmap, фейковые сервисы).

        Использование:
          RenderHarness [--only <префиксы через запятую>]... [--out <папка>] [префиксы...]
          RenderHarness --list
          RenderHarness --help

        Позиционные аргументы и --only — префиксы имён сценариев (settings-tab5, update, music).
        Без аргументов рендерятся все сценарии по очереди.
        По умолчанию вывод — RenderHarness/renders рядом с проектом; старые PNG не удаляются.
        Коды выхода: 0 — ок, 1 — есть упавшие сценарии, 2 — неверные аргументы.
        """;

    [STAThread]
    private static void Main(string[] args)
    {
        var patterns = new List<string>();
        string? outArg = null;
        bool listOnly = false;
        bool helpOnly = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--list" or "-l":
                    listOnly = true;
                    break;
                case "--help" or "-h":
                    helpOnly = true;
                    break;
                case "--only":
                    if (i + 1 >= args.Length) { ExitUsage("пропущено значение после --only"); return; }
                    AddPatterns(patterns, args[++i]);
                    break;
                case "--out":
                    if (i + 1 >= args.Length) { ExitUsage("пропущено значение после --out"); return; }
                    outArg = args[++i];
                    break;
                default:
                    if (args[i].StartsWith("--only=", StringComparison.Ordinal))
                        AddPatterns(patterns, args[i]["--only=".Length..]);
                    else if (args[i].StartsWith("--out=", StringComparison.Ordinal))
                        outArg = args[i]["--out=".Length..];
                    else if (args[i].StartsWith('-'))
                    {
                        ExitUsage($"неизвестная опция: {args[i]}");
                        return;
                    }
                    else
                        AddPatterns(patterns, args[i]);
                    break;
            }
        }

        var scenarios = BuildScenarios();

        if (helpOnly)
        {
            Console.WriteLine(Usage);
            Console.WriteLine();
            PrintScenarioList(scenarios);
            Environment.Exit(0);
        }

        if (listOnly)
        {
            PrintScenarioList(scenarios);
            Environment.Exit(0);
        }

        var selected = patterns.Count == 0
            ? scenarios
            : scenarios.Where(s => patterns.Any(p => s.Name.StartsWith(p, StringComparison.Ordinal))).ToArray();

        if (selected.Length == 0)
        {
            Console.Error.WriteLine($"Ни один сценарий не совпал с фильтрами: {string.Join(", ", patterns)}");
            PrintScenarioList(scenarios);
            Environment.Exit(2);
        }

        _outDir = outArg is null
            ? Path.Combine(FindHarnessProjectDir(), "renders")
            : Path.GetFullPath(outArg);
        Directory.CreateDirectory(_outDir);
        Console.WriteLine($"Сценариев выбрано: {selected.Length} из {scenarios.Length}; вывод: {_outDir}");

        try { RunAll(selected); }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(_outDir, "crash.txt"), ex.ToString());
            Console.WriteLine("CRASH: " + ex);
            Environment.Exit(1);
        }

        Environment.Exit(_failures == 0 ? 0 : 1);
    }

    private static void ExitUsage(string error)
    {
        Console.Error.WriteLine(error);
        Console.Error.WriteLine(Usage);
        Environment.Exit(2);
    }

    private static void AddPatterns(List<string> patterns, string value)
    {
        foreach (string part in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string trimmed = part.Trim().TrimEnd('*');
            if (trimmed.Length > 0) patterns.Add(trimmed);
        }
    }

    private static void PrintScenarioList((string Name, Action Body)[] scenarios)
    {
        Console.WriteLine("Сценарии:");
        foreach (var (name, _) in scenarios) Console.WriteLine($"  {name}");
    }

    private static string FindHarnessProjectDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RenderHarness.csproj"))) return dir.FullName;
            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }

    private static void RunAll((string Name, Action Body)[] selected)
    {
        var app = new Application();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/ProjectCapricorn;component/Themes/CapricornTheme.xaml", UriKind.Absolute)
        });
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/AppResources.xaml", UriKind.Absolute)
        });
        app.DispatcherUnhandledException += (_, e) =>
        {
            Log.Add($"[UNHANDLED] {e.Exception.GetType().Name}: {e.Exception.Message}");
            FlushLog();
            e.Handled = true;
        };
        Log.Add($"run: {string.Join(", ", selected.Select(s => s.Name))}");
        FlushLog();

        foreach (var (name, body) in selected) Scenario(name, body);

        FlushLog();
        Console.WriteLine(string.Join(Environment.NewLine, Log));
    }

    private static void FlushLog()
    {
        try { File.WriteAllLines(Path.Combine(_outDir, "harness-log.txt"), Log); } catch { }
    }

    private static void Scenario(string name, Action body)
    {
        try
        {
            body();
            Log.Add($"[OK] {name}");
        }
        catch (Exception ex)
        {
            _failures++;
            Log.Add($"[FAIL] {name}: {ex.GetType().Name}: {ex.Message}");
            HideAllWindows();
        }
        FlushLog();
    }

    private static void HideAllWindows()
    {
        foreach (Window w in Application.Current.Windows.Cast<Window>().ToList())
        {
            try { if (w.IsVisible) w.Hide(); } catch { }
        }
    }

    private static void Pump(int ms)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(ms), DispatcherPriority.Background,
            (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    private static void Render(Window w, string name)
    {
        w.UpdateLayout();
        double aw = w.ActualWidth, ah = w.ActualHeight;
        if (aw <= 0 || ah <= 0) throw new InvalidOperationException($"zero size {aw}x{ah}");
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(w);
        int px = Math.Max(1, (int)Math.Ceiling(aw * dpi.PixelsPerInchX / 96.0));
        int py = Math.Max(1, (int)Math.Ceiling(ah * dpi.PixelsPerInchY / 96.0));
        var rtb = new RenderTargetBitmap(px, py, dpi.PixelsPerInchX, dpi.PixelsPerInchY, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(w);
        var path = Path.Combine(_outDir, name + ".png");
        using var fs = File.Create(path);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        enc.Save(fs);
        Log.Add($"  rendered {name}.png {px}x{py}");
    }

    private static T Find<T>(Window w, string name) where T : FrameworkElement
        => w.FindName(name) as T ?? throw new InvalidOperationException($"FindName failed: {name}");

    private static void InvokePrivate(object obj, string method, params object?[] args)
    {
        var m = obj.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"method not found: {method}");
        m.Invoke(obj, args);
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject
    {
        int count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T typed) yield return typed;
            foreach (var d in FindAll<T>(child)) yield return d;
        }
    }

    private static void ScrollVisibleToEnd(Window w)
    {
        foreach (var sv in FindAll<ScrollViewer>(w))
        {
            if (sv.ActualWidth > 0 && sv.ActualHeight > 0)
            {
                sv.ScrollToEnd();
                sv.UpdateLayout();
                return;
            }
        }
    }
}
