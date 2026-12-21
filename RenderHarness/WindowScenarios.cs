using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace RenderHarness;

internal static partial class Program
{
    private static string LongNotes() => """
        ## Что нового

        - Добавлена поддержка **очень длинных** строк без пробелов: Abcdefghijklmnopqrstuvwxyz0123456789Abcdefghijklmnopqrstuvwxyz0123456789Abcdefghijklmnopqrstuvwxyz
        - Исправлен баг, о котором сообщали на GitHub Actions при сборке релиза в окружении Windows

        ```
        dotnet build ProjectCapricorn.slnx -c Release --very-long-switch-without-spaces-abcdefghijklmnopqrstuvwxyz0123456789
        ```

        | Штатная строка таблицы | Значение |
        |---|---|
        | Короткое | 1 |

        Ссылка на релиз: https://github.com/xTerionsilker/project-capricorn/releases/tag/v2.3.0-beta.12-with-a-very-long-suffix-for-overflow-testing-purposes-only
        """;

    private static List<ReleaseHistoryItem> SampleReleases() =>
    [
        new("v2.2.0-release", "Релиз 2.2.0 — SPINE DECK", "09.12.2026", false, true, "Короткие заметки текущего релиза."),
        new("v2.3.0-beta.12", "Бета с длинными заметками", "08.12.2026", true, false, LongNotes()),
        new("v2.1.0", "Релиз 2.1.0", "01.12.2026", false, false, "Обычные заметки релиза без наворотов."),
    ];

    private static void HelpCommands()
    {
        var w = new HelpWindow(Sound, new FakeUpdateService { Releases = SampleReleases() }, UrlOpener);
        w.Show(); Pump(450);
        Render(w, "help-commands-collapsed");
        var expanders = FindAll<Expander>(w).ToList();
        if (expanders.Count > 0) expanders[0].IsExpanded = true;
        if (expanders.Count > 1) expanders[1].IsExpanded = true;
        Pump(300);
        Render(w, "help-commands-expanded");
        w.Hide();
    }

    private static void HelpVersions()
    {
        var w = new HelpWindow(Sound, new FakeUpdateService { Releases = SampleReleases() }, UrlOpener);
        w.Show(); Pump(450);
        Find<TabControl>(w, "HelpTabControl").SelectedIndex = 1;
        Pump(500);
        Render(w, "help-versions-list");
        var visible = FindAll<Expander>(w).Where(e => e.IsVisible).ToList();
        // Первый релиз (текущий) раскрыт по умолчанию — раскрываем второй, с длинными заметками.
        var target = visible.Count > 1 ? visible[1] : visible.FirstOrDefault();
        if (target != null) target.IsExpanded = true;
        Pump(400);
        ScrollVisibleToEnd(w);
        Pump(200);
        Render(w, "help-versions-expanded");
        w.Hide();
    }

    private static void HelpVersionsEmpty()
    {
        var w = new HelpWindow(Sound, new FakeUpdateService { Releases = [] }, UrlOpener);
        w.Show(); Pump(450);
        Find<TabControl>(w, "HelpTabControl").SelectedIndex = 1;
        Pump(500);
        Render(w, "help-versions-empty");
        w.Hide();
    }

    private static void HelpVersionsError()
    {
        var svc = new FakeUpdateService { ReleaseError = new HttpRequestException("Сеть недоступна (simulated)") };
        var w = new HelpWindow(Sound, svc, UrlOpener);
        w.Show(); Pump(450);
        Find<TabControl>(w, "HelpTabControl").SelectedIndex = 1;
        Pump(600);
        Render(w, "help-versions-error");
        w.Hide();
    }

    private static void TerminalDefault()
    {
        var w = new CommandTerminalWindow(_ => true, Sound);
        w.Show(); Pump(450);
        Render(w, "terminal-default");
        w.Hide();
    }

    private static void TerminalHelp()
    {
        var w = new CommandTerminalWindow(_ => true, Sound);
        w.Show(); Pump(450);
        Find<TextBox>(w, "CommandInputBox").Text = "help";
        InvokePrivate(w, "SubmitCurrentCommand");
        Pump(250);
        Render(w, "terminal-help-output");
        w.Hide();
    }

    private static void TerminalLong()
    {
        var w = new CommandTerminalWindow(_ => true, Sound);
        w.Show(); Pump(450);
        w.AppendOutput(new string('A', 320));
        w.AppendOutput("Обычная длинная строка вывода с пробелами, которая должна переноситься по ширине окна терминала без горизонтальной прокрутки и без обрезки по краям.");
        Find<TextBox>(w, "CommandInputBox").Text = "найди " + new string('x', 180);
        Pump(250);
        Render(w, "terminal-long-lines");
        w.Hide();
    }

    private static void UpdateNormal()
    {
        var info = new UpdateInfo("2.3.0", "v2.3.0", "Краткие заметки релиза.\n\n- Пункт первый\n- Пункт второй",
            "https://example.invalid/pkg.zip", "ProjectCapricorn.zip", 48L * 1024 * 1024);
        var w = new UpdateDialogWindow(info, new FakeUpdateService(), _ => { }, null, Sound, UrlOpener);
        w.Show(); Pump(450);
        Render(w, "update-normal");
        w.Hide();
    }

    private static void UpdateLong()
    {
        var longInfo = new UpdateInfo("2.3.0-beta.12-long", "v2.3.0-beta.12-with-long-tag", LongNotes(),
            "https://example.invalid/pkg.zip", "ProjectCapricorn.zip", 0);
        var w = new UpdateDialogWindow(longInfo, new FakeUpdateService(), _ => { }, null, Sound, UrlOpener);
        w.Show(); Pump(450);
        Render(w, "update-long");
        w.Hide();
    }

    private static void UpdateDownloading()
    {
        var longInfo = new UpdateInfo("2.3.0-beta.12-long", "v2.3.0-beta.12-with-long-tag", LongNotes(),
            "https://example.invalid/pkg.zip", "ProjectCapricorn.zip", 0);
        var w = new UpdateDialogWindow(longInfo, new FakeUpdateService(), _ => { }, null, Sound, UrlOpener);
        w.Show(); Pump(450);
        Find<FrameworkElement>(w, "ProgressPanel").Visibility = Visibility.Visible;
        ((TextBlock)Find<FrameworkElement>(w, "StatusText")).Text = "Загрузка обновления… 47%";
        ((ProgressBar)Find<FrameworkElement>(w, "DownloadProgressBar")).Value = 47;
        Find<Button>(w, "UpdateBtn").IsEnabled = false;
        Find<Button>(w, "SkipBtn").IsEnabled = false;
        Find<Button>(w, "LaterBtn").Content = "[ОТМЕНА]";
        Pump(250);
        Render(w, "update-downloading");
        w.Hide();
    }

    private static void UpdateStatusDecoding()
    {
        var info = new UpdateInfo("2.3.0", "v2.3.0", "Краткие заметки релиза.",
            "https://example.invalid/pkg.zip", "ProjectCapricorn.zip", 48L * 1024 * 1024);
        var w = new UpdateDialogWindow(info, new FakeUpdateService(), _ => { }, null, Sound, UrlOpener);
        w.Show(); Pump(450);
        Find<FrameworkElement>(w, "ProgressPanel").Visibility = Visibility.Visible;
        InvokePrivate(w, "SetStatus", "Распаковка и перезапуск…", true);
        Pump(150); // середина декода статус-строки
        Render(w, "update-status-decoding");
        w.Hide();
    }

    private static void ReminderAlertReminderScenario()
    {
        var alert = new PlannerAlert(
            PlannerAlertKind.Reminder,
            Guid.NewGuid(),
            "Позвонить маме",
            null,
            DateTime.Now.AddMinutes(-5),
            null,
            true);
        var w = new ReminderAlertWindow(alert, Sound, () => { }, _ => { }, () => { });
        w.Show(); Pump(450);
        Render(w, "reminder-alert");
        w.Hide();
    }

    private static void ReminderAlertCalendarLongScenario()
    {
        DateTime start = DateTime.Now.AddMinutes(10);
        var alert = new PlannerAlert(
            PlannerAlertKind.CalendarEvent,
            Guid.NewGuid(),
            "Очень длинное название совещания с командой, которое должно переноситься по ширине окна без обрезки",
            "Подключиться заранее, подготовить отчёт за месяц и длинный список вопросов для обсуждения на встрече с командой проекта.",
            start.AddMinutes(-15),
            start,
            false);
        var w = new ReminderAlertWindow(alert, Sound, () => { }, _ => { }, () => { });
        w.Show(); Pump(450);
        Render(w, "reminder-alert-calendar-long");
        w.Hide();
    }

    private static void BubbleShort()
    {
        var w = new SpeechBubbleWindow();
        w.ShowText("Привет! Капри на связи, оператор.", "[SYS//GREET]", "ACTIVE", 60);
        Pump(600);
        w.UpdateLayout();
        Render(w, "bubble-short");
        w.Hide();
    }

    private static void BubbleLong()
    {
        var w = new SpeechBubbleWindow();
        w.ShowText(
            "Это очень длинная реплика Капри, которая должна переноситься по заданной ширине облачка и не выходить за его границы ни при коротких, ни при очень длинных словах вроде Abcdefghijklmnopqrstuvwxyz0123456789.",
            "[SYS//VERY_LONG_HEADER_WITHOUT_SPACES_0123456789ABCDEF]", "STATUS_WITH_LONG_TEXT_0123456789", 60);
        Pump(1400); // декод длинной реплики (~850 мс + паузы на пунктуации) должен завершиться
        w.UpdateLayout();
        Render(w, "bubble-long");
        w.Hide();
    }

    private static void BubbleDecoding()
    {
        var w = new SpeechBubbleWindow();
        w.ShowText(
            "Капри на связи, оператор. Слышу тебя прекрасно — не вздумай выключать меня без спроса.",
            "[CAPRI//VOICE]", "ACTIVE", 60);
        Pump(280); // середина декода: слева текст, справа глитч-статика
        w.UpdateLayout();
        Render(w, "bubble-decoding");
        w.Hide();
    }

    private static void TranscriptIdle()
    {
        var w = new SpeechTranscriptWindow();
        w.Show(); Pump(300);
        Render(w, "transcript-idle");
        w.Hide();
    }

    private static void TranscriptShort()
    {
        var w = new SpeechTranscriptWindow();
        w.SetActive(true, "GIGAAM-V4");
        w.SetTranscript("Капри, открой спотифай и поставь плейлист");
        Pump(600);
        w.UpdateLayout();
        Render(w, "transcript-short");
        w.Hide();
    }

    private static void TranscriptNewTail()
    {
        var w = new SpeechTranscriptWindow();
        w.SetActive(true, "GIGAAM-V4");
        w.SetTranscript("Капри, открой");
        Pump(600); // первый partial устоялся в белый
        w.SetTranscript("Капри, открой спотифай и поставь плейлист");
        Pump(150); // новый хвост ещё вспыхивает зелёным
        w.UpdateLayout();
        Render(w, "transcript-new-tail");
        w.Hide();
    }

    private static void TranscriptLong()
    {
        var w = new SpeechTranscriptWindow();
        w.SetActive(true, "GIGAAM-V4");
        w.SetTranscript("Это очень длинная расшифровка речи без остановки на протяжении долгого времени, которая должна корректно переноситься внутри плашки транскрипта и не ломать её размер и позицию рядом с персонажем Abcdefghijklmnopqrstuvwxyz0123456789.");
        Pump(600);
        w.UpdateLayout();
        Render(w, "transcript-long");
        w.Hide();
    }

    private static void PowerShutdown()
    {
        var w = new PowerTransitionOverlayWindow(new Rect(0, 0, 900, 600), SystemPowerAction.Shutdown, Sound, () => { });
        w.Show(); Pump(500);
        Render(w, "power-shutdown");
        w.Hide();
    }

    private static void PowerLock()
    {
        var w = new PowerTransitionOverlayWindow(new Rect(0, 0, 900, 600), SystemPowerAction.Lock, Sound, () => { });
        w.Show(); Pump(500);
        Render(w, "power-lock");
        w.Hide();
    }

    private static void FirstRunIntrusionScenario()
    {
        var w = new FirstRunIntrusionOverlayWindow(new Rect(0, 0, 900, 600), Sound, () => { }, () => { });
        w.Show(); Pump(900);
        Render(w, "first-run-intrusion-early");
        Pump(2900);
        Render(w, "first-run-intrusion-reveal");
        w.Close();
        Pump(200);
    }

    private static void ScreenGlitchScenario()
    {
        var w = new ScreenGlitchOverlayWindow();
        w.SyncBounds(new Rect(0, 0, 900, 600));
        w.Show();
        w.RenderArtifacts(24, 24, 0.6, 120, 0.5, 0.95, true);
        Pump(150);
        Render(w, "screen-glitch-artifacts");
        w.RenderArtifacts(16, 16, 0.45, 18, 0.35, 0.7, true, new Point(450, 300), 170);
        Pump(150);
        Render(w, "screen-glitch-localized");
        w.Hide();
    }

    private static void GlitchTrailScenario()
    {
        var w = new GlitchTrailOverlayWindow();
        w.SyncBounds(new Rect(0, 0, 900, 600));
        w.EmitTrail(new Point(60, 80), 140, 140, null, true, 2, 0.2);
        w.EmitTrail(new Point(220, 160), 140, 140, null, true, 2, 0.2);
        w.EmitTrail(new Point(420, 120), 140, 140, null, true, 2, 0.2);
        w.EmitTrail(new Point(620, 220), 140, 140, null, true, 2, 0.2);
        Pump(180);
        Render(w, "glitch-trail");
        w.Hide();
    }

    private static void LightningScenario()
    {
        LightningOverlayWindow.StrikeCinematic(
            LightningKind.Arrive,
            new Point(150, 120), new Point(650, 420),
            preStrikeMs: 600, strikeMs: 1400,
            shockwaveRadius: 120, targetBounds: new Rect(0, 0, 900, 600));
        Pump(330);
        var overlay = Application.Current.Windows.Cast<Window>()
            .FirstOrDefault(x => x.GetType() == typeof(LightningOverlayWindow))
            ?? throw new InvalidOperationException("lightning overlay not found");
        Render(overlay, "lightning-leader");
        Pump(670);
        Render(overlay, "lightning-strike");
        Pump(1050);
        Render(overlay, "lightning-scar");
        Pump(400);
    }

    private static void DepartArriveScenario()
    {
        var coord = new FakeCoordinator();
        var w = new ProjectCapricorn.MainWindow(_ => coord, launchedViaUsb: false);
        w.Show();
        Pump(800);

        w.DepartWithLightning();
        Pump(300);
        Render(w, "capri-depart-slip");
        Pump(700);

        w.ArriveWithLightning();
        Pump(300);
        Render(w, "capri-arrive-materialize");
        Pump(400);
        Render(w, "capri-arrive-settled");
        w.Hide();
    }

    private static void VerifyPerchMonitors()
    {
        foreach (var monitor in DisplayMonitorHelper.GetMonitors())
        {
            if (!ForegroundWindowDetector.TryGetTaskbar(monitor, out var bar))
            {
                Log.Add($"{monitor.DisplayLabel} — нет доступной панели");
                continue;
            }

            var geometry = bar.Geometry(monitor);
            int fits = CapriPerchCalculator.Poses.Count(pose =>
                CapriPerchCalculator.TryCalculate(geometry, 256, 40, pose, 0.5, out _));
            Log.Add($"{monitor.DisplayLabel} — {geometry.Surface} DIP, edge={bar.Edge}, poses={fits}");
        }
    }

    private static void PerchScenario(string name)
    {
        var capri = new ProjectCapricorn.MainWindow(_ => new FakeCoordinator());
        capri.ApplyScale(100);
        var rotation = (RotateTransform)capri.FindName("PerchRotation");
        var body = (Grid)capri.Content;
        capri.Content = null;
        var scene = new Canvas { Width = 480, Height = 440, ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(4, 0, 20)) };
        var w = new Window { Content = scene, WindowStyle = WindowStyle.None, SizeToContent = SizeToContent.WidthAndHeight };
        var (surface, edge) = name switch
        {
            "perch-taskbar-top" => (new Rect(0, 0, 480, 48), PerchEdge.Bottom),
            "perch-taskbar-bottom" => (new Rect(0, 392, 480, 48), PerchEdge.Top),
            "perch-taskbar-left" => (new Rect(0, 0, 48, 440), PerchEdge.Right),
            "perch-taskbar-right" => (new Rect(432, 0, 48, 440), PerchEdge.Left),
            _ => (new Rect(14, 255, 452, 185), PerchEdge.Top)
        };
        var kind = name.StartsWith("perch-taskbar") ? PerchSurfaceKind.Taskbar : PerchSurfaceKind.Window;
        var geometry = new PerchSurfaceGeometry(surface, new(0, 0, 480, 440), edge, kind);
        var backdrop = new Border { Width = surface.Width, Height = surface.Height,
            Background = new SolidColorBrush(Color.FromArgb(65, 40, 95, 224)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(116, 56, 229)), BorderThickness = new Thickness(2) };
        Canvas.SetLeft(backdrop, surface.Left);
        Canvas.SetTop(backdrop, surface.Top);
        scene.Children.Add(backdrop);
        scene.Children.Add(body);

        void Place(CapriPerchPose pose)
        {
            if (!CapriPerchCalculator.TryCalculate(geometry, 256, 40, pose, 0.5, out var p))
                throw new InvalidOperationException(name);
            InvokePrivate(capri, "SetCurrentSprite", pose.SpriteIndex);
            rotation.Angle = p.Angle;
            Canvas.SetLeft(body, p.Frame.Left);
            Canvas.SetTop(body, p.Frame.Top);
        }

        Place(name switch
        {
            "perch-taskbar-left" => CapriPerchCalculator.LieSprite2,
            "perch-taskbar-top" => CapriPerchCalculator.LieSprite5,
            "perch-taskbar-right" => CapriPerchCalculator.SitSprite4,
            _ => CapriPerchCalculator.SitSprite1
        });
        w.Show();
        Pump(120);
        if (name == "perch-pose-shift")
        {
            Render(w, name + "-before");
            Place(CapriPerchCalculator.LieSprite5);
            InvokePrivate(capri, "PlayPerchMotion", -9d, 0.89);
            Pump(100);
        }
        if (name == "perch-slip-return")
        {
            Canvas.SetTop(body, Canvas.GetTop(body) + 60);
            InvokePrivate(capri, "PlayPerchMotion", 10d, 0.94);
            Pump(100);
            Render(w, name + "-slip");
            Place(CapriPerchCalculator.SitSprite1);
            InvokePrivate(capri, "PlayPerchMotion", -12d, 0.90);
            Pump(300);
        }
        Render(w, name);
        w.Hide();
    }

    private static void MainWindowScenario()
    {
        var coord = new FakeCoordinator();
        var w = new ProjectCapricorn.MainWindow(_ => coord, launchedViaUsb: false);
        var coordField = typeof(ProjectCapricorn.MainWindow).GetField("_coordinator", BindingFlags.NonPublic | BindingFlags.Instance);
        Log.Add($"main-window coordinator type={coordField?.GetValue(w)?.GetType().FullName}");
        w.Show();
        Pump(900);
        w.Opacity = 1;
        Pump(200);
        Render(w, "main-window");
        w.Hide();
    }

    private static void CapriSwayScenario()
    {
        var coord = new FakeCoordinator();
        var w = new ProjectCapricorn.MainWindow(_ => coord, launchedViaUsb: false);
        w.Show();
        Pump(900);
        w.Opacity = 1;
        Pump(200);

        // Заморозка покачивания на естественном пике: наклон у максимума,
        // дрейфы X/Y на разных фазах своих периодов — спрайт смещён относительно ауры.
        var sway = Find<Grid>(w, "SwayContainer");
        var group = (TransformGroup)sway.RenderTransform!;
        var rotate = (RotateTransform)group.Children[0];
        var translate = (TranslateTransform)group.Children[1];
        rotate.BeginAnimation(RotateTransform.AngleProperty, null);
        translate.BeginAnimation(TranslateTransform.XProperty, null);
        translate.BeginAnimation(TranslateTransform.YProperty, null);
        rotate.Angle = 1.1;
        translate.X = 2.4;
        translate.Y = 1.0;
        Log.Add($"verify-sway angle={rotate.Angle:F2} x={translate.X:F2} y={translate.Y:F2}");

        Pump(150);
        Render(w, "capri-sway");
        w.Hide();
    }
}
