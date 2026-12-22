using System.IO;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CommandDispatcherTests
{
    // Дефолты — только фейки: реальные сервисы трогают живую систему
    // (play/pause Spotify по WM_APPCOMMAND, удаление %TEMP%, скан реестра, громкость, запуск программ).
    private static CommandDispatcher CreateDispatcher(
        IMusicMediaService? media = null,
        ISpeechBubblePresenter? bubble = null,
        ISoundPlayer? sound = null,
        IExternalUrlOpenerService? urlOpener = null,
        Func<Task<string>>? checkUpdates = null,
        IRegistryAuditService? registryAudit = null,
        ITempCleanupService? tempCleanup = null,
        ISystemVolumeService? volume = null,
        ISystemPowerService? power = null,
        IProgramLauncherService? programLauncher = null,
        IProcessKillerService? processKiller = null,
        IBrowserCleanupService? browserCleanup = null,
        Action? shutdownApp = null,
        Action<SystemPowerAction, Action>? executePowerWithAnimation = null,
        IYouTubeService? youTube = null,
        IFocusModeService? focusMode = null,
        IPerformanceService? performance = null,
        IReadOnlyList<LaunchPreset>? launchPresets = null,
        IReminderService? reminders = null,
        ICalendarService? calendar = null,
        Func<PlannerAlertResponse, TimeSpan, bool>? plannerAlertHandler = null,
        Action? openPlanner = null,
        Func<DateTime>? plannerClock = null,
        IVoiceAliasMemoryService? voiceAliases = null,
        Func<bool>? fuzzyEnabledProvider = null) =>
        new(
            media ?? new FakeMusicMediaService(),
            bubble ?? new RecordingBubblePresenter(),
            registryAudit ?? new FakeRegistryAuditService(),
            tempCleanup ?? new FakeTempCleanupService(),
            volume ?? new FakeVolumeService(),
            power ?? new FakePowerService(),
            programLauncher ?? new FakeProgramLauncher(),
            processKiller ?? new FakeProcessKiller(),
            browserCleanup ?? new FakeBrowserCleanupService(),
            sound: sound,
            urlOpener: urlOpener ?? new RecordingUrlOpener(),
            checkUpdates: checkUpdates,
            shutdownApp: shutdownApp,
            executePowerWithAnimation: executePowerWithAnimation,
            youTube: youTube ?? new FakeYouTubeService(),
            focusMode: focusMode,
            performance: performance,
            launchPresetsProvider: launchPresets is null ? null : () => launchPresets,
            reminders: reminders,
            calendar: calendar,
            plannerAlertHandler: plannerAlertHandler,
            openPlanner: openPlanner,
            plannerClock: plannerClock,
            voiceAliases: voiceAliases,
            fuzzyMatchingEnabledProvider: fuzzyEnabledProvider);
    [Theory]
    [InlineData("гугл погода в москве", "https://www.google.com/search?q=%D0%BF%D0%BE%D0%B3%D0%BE%D0%B4%D0%B0%20%D0%B2%20%D0%BC%D0%BE%D1%81%D0%BA%D0%B2%D0%B5")]
    [InlineData("загугли C# 13", "https://www.google.com/search?q=C%23%2013")]
    [InlineData("погугли котики", "https://www.google.com/search?q=%D0%BA%D0%BE%D1%82%D0%B8%D0%BA%D0%B8")]
    [InlineData("найди в гугле рецепт", "https://www.google.com/search?q=%D1%80%D0%B5%D1%86%D0%B5%D0%BF%D1%82")]
    [InlineData("найди в google dotnet", "https://www.google.com/search?q=dotnet")]
    [InlineData("поиск в гугле новости", "https://www.google.com/search?q=%D0%BD%D0%BE%D0%B2%D0%BE%D1%81%D1%82%D0%B8")]
    [InlineData("Google WPF", "https://www.google.com/search?q=WPF")]
    public void Execute_GoogleCommandWithAliases_OpensEncodedGoogleSearchUrl(string input, string expectedUrl)
    {
        var opener = new RecordingUrlOpener();
        var dispatcher = CreateDispatcher(urlOpener: opener);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedUrl, opener.LastOpenedUrl);
    }

    [Theory]
    [InlineData("гугл   ")]
    [InlineData("неизвестная команда")]
    [InlineData("")]
    public void Execute_EmptyGoogleQueryOrUnknownCommand_ReturnsFalseWithoutOpeningBrowser(string input)
    {
        var opener = new RecordingUrlOpener();
        var dispatcher = CreateDispatcher(urlOpener: opener);

        bool result = dispatcher.Execute(input);

        Assert.False(result);
        Assert.Null(opener.LastOpenedUrl);
    }

    [Theory]
    [InlineData("обновление")]
    [InlineData("Обнови")]
    [InlineData("проверь обновления")]
    [InlineData("update")]
    public void Execute_UpdateCommandWithAliases_InvokesCheckUpdatesAndReturnsTrue(string input)
    {
        bool invoked = false;
        var dispatcher = CreateDispatcher(
            checkUpdates: () =>
            {
                invoked = true;
                return Task.FromResult("Установлена последняя версия");
            });

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.True(invoked);
    }

    [Theory]
    [InlineData("реестр", true)]
    [InlineData("проверь реестр", true)]
    [InlineData("registry", true)]
    [InlineData("отчистить", false)]
    [InlineData("очистить", false)]
    [InlineData("cleanup", false)]
    public void Execute_SystemMaintenanceCommands_ReturnTrue(string input, bool expectRegistryAudit)
    {
        var registryAudit = new FakeRegistryAuditService();
        var tempCleanup = new FakeTempCleanupService();
        var dispatcher = CreateDispatcher(registryAudit: registryAudit, tempCleanup: tempCleanup);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectRegistryAudit ? 1 : 0, registryAudit.ScanCount);
        Assert.Equal(expectRegistryAudit ? 0 : 1, tempCleanup.CleanCount);
    }

    [Fact]
    public void Execute_VolumeCommands_UpdateFakeVolumeService()
    {
        var fakeVolume = new FakeVolumeService { Volume = 40 };
        var dispatcher = CreateDispatcher(volume: fakeVolume);

        Assert.True(dispatcher.Execute("замутить"));
        Assert.True(fakeVolume.Muted);

        Assert.True(dispatcher.Execute("размутить"));
        Assert.False(fakeVolume.Muted);

        Assert.True(dispatcher.Execute("громкость 75"));
        Assert.Equal(75, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("больше на 10"));
        Assert.Equal(85, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("меньше на двадцать"));
        Assert.Equal(65, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("громче"));
        Assert.Equal(75, fakeVolume.Volume);

        Assert.True(dispatcher.Execute("тише"));
        Assert.Equal(65, fakeVolume.Volume);
    }

    [Fact]
    public void Execute_PowerCommands_InvokeFakePowerServiceAndRejectInvalidArg()
    {
        var fakePower = new FakePowerService();
        var dispatcher = CreateDispatcher(power: fakePower);

        Assert.True(dispatcher.Execute("питание Выключить"));
        Assert.Equal("shutdown", fakePower.LastAction);

        Assert.True(dispatcher.Execute("питание Перезагрузить"));
        Assert.Equal("restart", fakePower.LastAction);

        Assert.True(dispatcher.Execute("питание Блокировать"));
        Assert.Equal("lock", fakePower.LastAction);

        Assert.False(dispatcher.Execute("питание неизвестно"));
    }

    [Theory]
    [InlineData("питание выключить", SystemPowerAction.Shutdown, "shutdown")]
    [InlineData("питание перезагрузить", SystemPowerAction.Restart, "restart")]
    [InlineData("питание блокировать", SystemPowerAction.Lock, "lock")]
    public void Execute_PowerCommands_WithAnimationCallback_DefersPowerOperationUntilAnimationCompletes(
        string command,
        SystemPowerAction expectedAction,
        string expectedPowerCall)
    {
        var fakePower = new FakePowerService();
        SystemPowerAction? animatedAction = null;
        Action? deferredOperation = null;

        var dispatcher = CreateDispatcher(
            power: fakePower,
            executePowerWithAnimation: (action, op) =>
            {
                animatedAction = action;
                deferredOperation = op;
            });

        Assert.True(dispatcher.Execute(command));
        Assert.Equal(expectedAction, animatedAction);
        Assert.Null(fakePower.LastAction);
        Assert.NotNull(deferredOperation);

        deferredOperation!();
        Assert.Equal(expectedPowerCall, fakePower.LastAction);
    }

    [Theory]
    [InlineData("Spotify.exe", true)]
    [InlineData("chrome.exe", false)]
    [InlineData(null, false)]
    public void MusicMediaService_IsSessionForProvider_MatchesExpectedSessions(string? appId, bool expected)
    {
        Assert.Equal(expected, MusicMediaService.IsSessionForProvider(appId, ProjectCapricorn.Models.MusicProvider.Spotify));
    }

    [Fact]
    public void Execute_MusicSearchCommand_OpensSpotifySearch()
    {
        // Реальный сервис допустим только с перехваченным openUri: без него SearchAndPlay делает Process.Start по spotify:-uri.
        string? openedUri = null;
        var mediaService = new MusicMediaService(uri => openedUri = uri) { Provider = ProjectCapricorn.Models.MusicProvider.Spotify };
        var dispatcher = CreateDispatcher(media: mediaService);

        bool result = dispatcher.Execute("найди трек Daft Punk");

        Assert.True(result);
        Assert.Equal("spotify:search:daft%20punk", openedUri);
    }

    [Fact]
    public void HelpWindow_GetCategories_ContainsCategorizedCommandsWithAliasesAndDescriptions()
    {
        var categories = ProjectCapricorn.Views.HelpWindow.GetCategories();

        Assert.Equal(8, categories.Count);
        Assert.Contains(categories, c => c.Title.Contains("ПРЕСЕТЫ", StringComparison.Ordinal));
        Assert.Contains(categories, c => c.Title.Contains("ПЛАН", StringComparison.Ordinal));
        foreach (var category in categories)
        {
            Assert.False(string.IsNullOrWhiteSpace(category.Title));
            Assert.False(string.IsNullOrWhiteSpace(category.CountBadge));
            Assert.NotEmpty(category.Commands);
            foreach (var cmd in category.Commands)
            {
                Assert.False(string.IsNullOrWhiteSpace(cmd.Name));
                Assert.False(string.IsNullOrWhiteSpace(cmd.Aliases));
                Assert.NotEmpty(cmd.AliasTokens);
                Assert.False(string.IsNullOrWhiteSpace(cmd.Description));
            }
        }
    }

    private static readonly DateTime PlannerNow = new(2026, 5, 4, 10, 0, 0);

    private static string CreatePlannerTempFile(string name) =>
        Path.Combine(Path.GetTempPath(), "capricorn-planner-tests-" + Guid.NewGuid().ToString("N"), name);

    private static void DeletePlannerTempDirectory(string filePath)
    {
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Execute_ReminderCreateRelative_CreatesReminderAndShowsBubble()
    {
        string file = CreatePlannerTempFile("reminders.json");
        try
        {
            var reminders = new ReminderService(file, () => PlannerNow);
            var bubble = new RecordingBubblePresenter();
            var dispatcher = CreateDispatcher(bubble: bubble, reminders: reminders, plannerClock: () => PlannerNow);

            bool result = dispatcher.Execute("напомни через 10 минут позвонить маме");

            Assert.True(result);
            ReminderItem item = Assert.Single(reminders.GetAll());
            Assert.Equal("позвонить маме", item.Title);
            Assert.Equal(PlannerNow.AddMinutes(10), item.DueAt);
            Assert.Equal("[PLAN//REMIND]", bubble.LastHeader);
            Assert.Contains("позвонить маме", bubble.LastMessage);
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_ReminderCreateTomorrowMorning_ParsesAbsoluteTime()
    {
        string file = CreatePlannerTempFile("reminders.json");
        try
        {
            var reminders = new ReminderService(file, () => PlannerNow);
            var dispatcher = CreateDispatcher(reminders: reminders, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("напомни завтра в 9 утра купить молоко"));

            ReminderItem item = Assert.Single(reminders.GetAll());
            Assert.Equal("купить молоко", item.Title);
            Assert.Equal(new DateTime(2026, 5, 5, 9, 0, 0), item.DueAt);
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_ReminderCreateWithoutTimeOrTitle_ShowsErrorAndCreatesNothing()
    {
        string file = CreatePlannerTempFile("reminders.json");
        try
        {
            var reminders = new ReminderService(file, () => PlannerNow);
            var bubble = new RecordingBubblePresenter();
            var dispatcher = CreateDispatcher(bubble: bubble, reminders: reminders, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("напомни позвонить маме"));
            Assert.Equal("[PLAN//ERROR]", bubble.LastHeader);
            Assert.True(dispatcher.Execute("напомни через 10 минут"));
            Assert.Empty(reminders.GetAll());
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_ReminderDelete_PendingSelectionBySpokenNumber()
    {
        string file = CreatePlannerTempFile("reminders.json");
        try
        {
            var reminders = new ReminderService(file, () => PlannerNow);
            reminders.Add("первое дело", PlannerNow.AddHours(1));
            reminders.Add("второе дело", PlannerNow.AddHours(2));
            var bubble = new RecordingBubblePresenter();
            var dispatcher = CreateDispatcher(bubble: bubble, reminders: reminders, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("удали напоминание"));
            Assert.True(dispatcher.HasPendingSelection);
            Assert.Contains("Что удалить", bubble.LastMessage);

            Assert.True(dispatcher.Execute("второй"));

            ReminderItem remaining = Assert.Single(reminders.GetAll());
            Assert.Equal("первое дело", remaining.Title);
            Assert.Contains("второе дело", bubble.LastMessage);
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_ReminderDeleteByNumberAndRescheduleAndComplete()
    {
        string file = CreatePlannerTempFile("reminders.json");
        try
        {
            var reminders = new ReminderService(file, () => PlannerNow);
            reminders.Add("первое дело", PlannerNow.AddHours(1));
            reminders.Add("второе дело", PlannerNow.AddHours(2));
            var dispatcher = CreateDispatcher(reminders: reminders, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("перенеси напоминание 2 на завтра в 9"));
            Assert.Equal(new DateTime(2026, 5, 5, 9, 0, 0), reminders.GetAll()[1].DueAt);

            Assert.True(dispatcher.Execute("выполни напоминание 1"));
            Assert.Single(reminders.GetAll());

            Assert.True(dispatcher.Execute("удали напоминание 1"));
            Assert.Empty(reminders.GetAll());
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_CalendarCreateWeekly_ParsesRecurrenceWeekdayAndTime()
    {
        string file = CreatePlannerTempFile("calendar.json");
        try
        {
            var calendar = new CalendarService(file, () => PlannerNow);
            var dispatcher = CreateDispatcher(calendar: calendar, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("создай событие каждую неделю в среду в 14 совещание"));

            CalendarEvent item = Assert.Single(calendar.GetAll());
            Assert.Equal("совещание", item.Title);
            Assert.Equal(CalendarRecurrence.Weekly, item.Recurrence);
            Assert.Equal(new DateTime(2026, 5, 6, 14, 0, 0), item.StartAt);
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_CalendarQueryTomorrow_ShowsEventTitle()
    {
        string file = CreatePlannerTempFile("calendar.json");
        try
        {
            var calendar = new CalendarService(file, () => PlannerNow);
            calendar.Add("созвон с командой", null, new DateTime(2026, 5, 5, 14, 0, 0), null,
                CalendarRecurrence.None, 15);
            var bubble = new RecordingBubblePresenter();
            var dispatcher = CreateDispatcher(bubble: bubble, calendar: calendar, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("что у меня завтра"));

            Assert.Contains("созвон с командой", bubble.LastMessage);
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_CalendarDelete_DistinguishesIndexFromTitleStartingWithNumber()
    {
        string file = CreatePlannerTempFile("calendar.json");
        try
        {
            var calendar = new CalendarService(file, () => PlannerNow);
            calendar.Add("стендап", null, PlannerNow.AddHours(1), null, CalendarRecurrence.None, 15);
            calendar.Add("1 мая", null, PlannerNow.AddHours(2), null, CalendarRecurrence.None, 15);
            var dispatcher = CreateDispatcher(calendar: calendar, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("удали событие 3"));
            Assert.Equal(2, calendar.GetAll().Count);
            Assert.False(dispatcher.HasPendingSelection);
            Assert.True(dispatcher.Execute("удали событие 1 мая"));
            Assert.Equal("стендап", Assert.Single(calendar.GetAll()).Title);
            Assert.True(dispatcher.Execute("удали событие 1"));
            Assert.Empty(calendar.GetAll());
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_CalendarDelete_PendingSelection()
    {
        string file = CreatePlannerTempFile("calendar.json");
        try
        {
            var calendar = new CalendarService(file, () => PlannerNow);
            calendar.Add("стендап", null, PlannerNow.AddHours(3), null, CalendarRecurrence.Daily, 15);
            var dispatcher = CreateDispatcher(calendar: calendar, plannerClock: () => PlannerNow);

            Assert.True(dispatcher.Execute("удали событие"));
            Assert.True(dispatcher.HasPendingSelection);
            Assert.True(dispatcher.Execute("первый"));
            Assert.Empty(calendar.GetAll());
        }
        finally { DeletePlannerTempDirectory(file); }
    }

    [Fact]
    public void Execute_PlannerAlertResponse_DelegatesAckAndSnooze()
    {
        PlannerAlertResponse? recordedResponse = null;
        TimeSpan recordedDelay = default;
        var dispatcher = CreateDispatcher(plannerAlertHandler: (response, delay) =>
        {
            recordedResponse = response;
            recordedDelay = delay;
            return true;
        });

        Assert.True(dispatcher.Execute("готово"));
        Assert.Equal(PlannerAlertResponse.Acknowledge, recordedResponse);

        Assert.True(dispatcher.Execute("отложи на полчаса"));
        Assert.Equal(PlannerAlertResponse.Snooze, recordedResponse);
        Assert.Equal(TimeSpan.FromMinutes(30), recordedDelay);
    }

    [Fact]
    public void Execute_OpenPlanner_InvokesCallback()
    {
        bool invoked = false;
        var dispatcher = CreateDispatcher(openPlanner: () => invoked = true);

        Assert.True(dispatcher.Execute("открой календарь"));
        Assert.True(invoked);
    }

    private sealed class FakeFocusModeService : IFocusModeService
    {
        public bool IsEnabled { get; private set; }
        public int ToggleCount { get; private set; }
        public event Action<bool>? StateChanged;

        public bool SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
            StateChanged?.Invoke(enabled);
            return enabled;
        }

        public bool Toggle()
        {
            ToggleCount++;
            return SetEnabled(!IsEnabled);
        }

        public void SyncFromSettings(bool enabled) => SetEnabled(enabled);
    }

    private sealed class FakePerformanceService : IPerformanceService
    {
        public int Calls { get; private set; }

        public PerformanceSnapshot GetSnapshot()
        {
            Calls++;
            return new PerformanceSnapshot(10, 20, 30, 4, 8, 40, 100, 250, 500, 100, 60, default);
        }
    }

    [Theory]
    [InlineData("фокус")]
    [InlineData("режим фокус")]
    [InlineData("тишина")]
    [InlineData("focus")]
    public void Execute_FocusAliases_ToggleMode(string input)
    {
        var focus = new FakeFocusModeService();
        var dispatcher = CreateDispatcher(focusMode: focus);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.True(focus.IsEnabled);
        Assert.Equal(1, focus.ToggleCount);
    }

    [Fact]
    public void Execute_PanicCommand_DisablesFocus()
    {
        var focus = new FakeFocusModeService();
        focus.SetEnabled(true);
        var dispatcher = CreateDispatcher(focusMode: focus);

        bool result = dispatcher.Execute("паника");

        Assert.True(result);
        Assert.False(focus.IsEnabled);
        Assert.Equal(0, focus.ToggleCount);
    }

    [Fact]
    public void Execute_PerformanceCommand_ReadsSnapshot()
    {
        var performance = new FakePerformanceService();
        var dispatcher = CreateDispatcher(performance: performance);

        bool result = dispatcher.Execute("нагрузка");

        Assert.True(result);
        Assert.Equal(1, performance.Calls);
    }

    private static FakeProgramLauncher CreatePresetLauncher()
    {
        var launcher = new FakeProgramLauncher();
        launcher.Candidates.Add(new("Spotify", @"C:\spotify.exe", "Пуск"));
        launcher.Candidates.Add(new("Discord", @"C:\discord.exe", "Пуск"));
        return launcher;
    }

    private static List<LaunchPreset> DefaultTestPresets() =>
    [
        new LaunchPreset { Name = "Хикка", Applications = ["chrome", "spotify", "discord"] },
        new LaunchPreset { Name = "Тыж программист", Applications = ["chrome", "spotify"] }
    ];

    [Theory]
    [InlineData("быстрый запуск хикка")]
    [InlineData("быстрый запуск пресета хикка")]
    [InlineData("пресет хикка")]
    [InlineData("присет хикка")]
    [InlineData("запусти пресет хикка")]
    [InlineData("Пресет Хикка.")]
    public void Execute_LaunchPresetCommand_LaunchesAllPresetApplications(string cmd)
    {
        var launcher = CreatePresetLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: DefaultTestPresets());

        bool result = dispatcher.Execute(cmd);

        Assert.True(result);
        Assert.Equal(["Google Chrome", "Spotify", "Discord"], launcher.LaunchedAll.Select(c => c.DisplayName).ToArray());
    }

    [Fact]
    public void Execute_LaunchPresetCommand_MatchesNameWithoutSpacesOrCase()
    {
        var launcher = CreatePresetLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: DefaultTestPresets());

        bool result = dispatcher.Execute("пресет ТЫЖПРОГРАММИСТ");

        Assert.True(result);
        Assert.Equal(["Google Chrome", "Spotify"], launcher.LaunchedAll.Select(c => c.DisplayName).ToArray());
    }

    [Fact]
    public void Execute_LaunchPresetCommand_SkipsMissingApplicationsAndLaunchesOthers()
    {
        var launcher = CreatePresetLauncher();
        var presets = new List<LaunchPreset>
        {
            new() { Name = "Смешанный", Applications = ["chrome", "неттакойпрограммы", "spotify"] }
        };
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: presets);

        bool result = dispatcher.Execute("быстрый запуск смешанный");

        Assert.True(result);
        Assert.Equal(["Google Chrome", "Spotify"], launcher.LaunchedAll.Select(c => c.DisplayName).ToArray());
    }

    [Fact]
    public void Execute_LaunchPresetCommand_ContinuesAfterLaunchFailure()
    {
        var launcher = CreatePresetLauncher();
        launcher.ThrowFor.Add("Spotify");
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: DefaultTestPresets());

        bool result = dispatcher.Execute("пресет хикка");

        Assert.True(result);
        Assert.Equal(["Google Chrome", "Discord"], launcher.LaunchedAll.Select(c => c.DisplayName).ToArray());
    }

    [Fact]
    public void Execute_UnknownLaunchPresetLaunchesNothing()
    {
        var launcher = CreatePresetLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: DefaultTestPresets());

        bool result = dispatcher.Execute("пресет небывалый");

        Assert.True(result);
        Assert.Empty(launcher.LaunchedAll);
    }

    [Fact]
    public void Execute_LaunchPresetCommand_WithoutProviderLaunchesNothing()
    {
        var launcher = CreatePresetLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        bool result = dispatcher.Execute("пресет хикка");

        Assert.True(result);
        Assert.Empty(launcher.LaunchedAll);
    }

    [Fact]
    public void Execute_EmptyLaunchPresetLaunchesNothing()
    {
        var launcher = CreatePresetLauncher();
        var presets = new List<LaunchPreset>
        {
            new() { Name = "Пустой", Applications = [] }
        };
        var dispatcher = CreateDispatcher(programLauncher: launcher, launchPresets: presets);

        bool result = dispatcher.Execute("пресет пустой");

        Assert.True(result);
        Assert.Empty(launcher.LaunchedAll);
    }

    [Theory]
    [InlineData("любимая", "[CAPRI//BELOVED]")]
    [InlineData("моя любимая", "[CAPRI//BELOVED]")]
    [InlineData("ты моя любимая", "[CAPRI//BELOVED]")]
    [InlineData("капри любимая", "[CAPRI//BELOVED]")]
    [InlineData("я тебя люблю", "[CAPRI//LOVE]")]
    [InlineData("люблю тебя", "[CAPRI//LOVE]")]
    [InlineData("красивая", "[CAPRI//COMPLIMENT]")]
    [InlineData("ты умница", "[CAPRI//COMPLIMENT]")]
    [InlineData("молодец", "[CAPRI//COMPLIMENT]")]
    [InlineData("ты лучшая", "[CAPRI//COMPLIMENT]")]
    [InlineData("как дела", "[CAPRI//STATUS]")]
    [InlineData("привет", "[CAPRI//HELLO]")]
    [InlineData("добрый день", "[CAPRI//HELLO]")]
    public void Execute_ConversationTriggers_ShowBubbleAndReturnTrue(string input, string expectedHeader)
    {
        var bubble = new RecordingBubblePresenter();
        var dispatcher = CreateDispatcher(bubble: bubble);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedHeader, bubble.LastHeader);
        Assert.False(string.IsNullOrWhiteSpace(bubble.LastMessage));
        Assert.False(dispatcher.HasPendingSelection);
    }

    [Theory]
    [InlineData("павуза")]
    [InlineData("паузу")]
    [InlineData("пауза пожалуйста")]
    [InlineData("паузаа")]
    public void Execute_MispronouncedPause_FuzzyMatchesPause(string input)
    {
        var media = new FakeMusicMediaService();
        var dispatcher = CreateDispatcher(media: media);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(1, media.PauseCount);
    }

    [Fact]
    public void Execute_MispronouncedNextTrack_FuzzyMatchesNext()
    {
        var media = new FakeMusicMediaService();
        var dispatcher = CreateDispatcher(media: media);

        Assert.True(dispatcher.Execute("следующую песню"));
        Assert.Equal(1, media.NextCount);
    }

    [Fact]
    public void Execute_MispronouncedVolumePrefix_SetsExactPercent()
    {
        var volume = new FakeVolumeService { Volume = 40 };
        var dispatcher = CreateDispatcher(volume: volume);

        Assert.True(dispatcher.Execute("громкост на 50"));
        Assert.Equal(50, volume.Volume);
    }

    [Fact]
    public void Execute_MispronouncedLaunchVerb_FuzzyPrefixLaunchesSelection()
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute("открий chrome"));
        Assert.True(dispatcher.HasPendingSelection);

        Assert.True(dispatcher.Execute("первый"));
        Assert.Equal("Google Chrome", launcher.Launched?.DisplayName);
    }

    [Fact]
    public void Execute_FuzzyMatchingDisabled_ExactStillWorksFuzzyDoesNot()
    {
        var media = new FakeMusicMediaService();
        var dispatcher = CreateDispatcher(media: media, fuzzyEnabledProvider: () => false);

        Assert.False(dispatcher.Execute("павуза"));
        Assert.Equal(0, media.PauseCount);

        Assert.True(dispatcher.Execute("пауза"));
        Assert.Equal(1, media.PauseCount);
    }

    [Fact]
    public void Execute_FuzzyDangerousPowerCommand_AsksConfirmationBeforeExecuting()
    {
        var power = new FakePowerService();
        var bubble = new RecordingBubblePresenter();
        SystemPowerAction? executedAction = null;
        var dispatcher = CreateDispatcher(
            power: power,
            bubble: bubble,
            executePowerWithAnimation: (action, operation) =>
            {
                executedAction = action;
                operation();
            });

        Assert.True(dispatcher.Execute("выключи"));
        Assert.Null(power.LastAction);
        Assert.Null(executedAction);
        Assert.Equal("[CMD::CONFIRM]", bubble.LastHeader);
        Assert.True(dispatcher.HasPendingConfirmation);

        Assert.True(dispatcher.Execute("да"));
        Assert.Equal(SystemPowerAction.Shutdown, executedAction);
        Assert.Equal("shutdown", power.LastAction);
        Assert.False(dispatcher.HasPendingConfirmation);
    }

    [Fact]
    public void Execute_FuzzyDangerousPowerCommand_CancelledByNo()
    {
        var power = new FakePowerService();
        var dispatcher = CreateDispatcher(power: power);

        Assert.True(dispatcher.Execute("выключи"));
        Assert.True(dispatcher.HasPendingConfirmation);

        Assert.True(dispatcher.Execute("нет"));

        Assert.Null(power.LastAction);
        Assert.False(dispatcher.HasPendingConfirmation);
    }

    [Fact]
    public void Execute_AmbiguousFuzzyCommand_AsksInsteadOfExecuting()
    {
        var browserCleanup = new FakeBrowserCleanupService();
        var opener = new RecordingUrlOpener();
        var dispatcher = CreateDispatcher(browserCleanup: browserCleanup, urlOpener: opener);

        Assert.True(dispatcher.Execute("историю"));
        Assert.True(dispatcher.HasPendingConfirmation);
        Assert.Null(browserCleanup.LastTargets);
        Assert.Null(opener.LastOpenedUrl);

        Assert.True(dispatcher.Execute("нет"));
        Assert.Null(browserCleanup.LastTargets);
        Assert.Null(opener.LastOpenedUrl);
    }

    [Fact]
    public void Execute_FuzzyMatch_LearnsTranscriptAndReplaysIt()
    {
        string folder = Path.Combine(Path.GetTempPath(), "capricorn-fuzzy-learn-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string aliasesFile = Path.Combine(folder, "voice_aliases.json");
        try
        {
            var memory = new VoiceAliasMemoryService(aliasesFile);
            var media = new FakeMusicMediaService();
            var dispatcher = CreateDispatcher(media: media, voiceAliases: memory);

            Assert.True(dispatcher.Execute("павуза"));
            Assert.Equal(1, media.PauseCount);
            Assert.Equal("pause", memory.TryMatch("павуза"));

            var mediaAfterRestart = new FakeMusicMediaService();
            var dispatcherAfterRestart = CreateDispatcher(
                media: mediaAfterRestart,
                voiceAliases: new VoiceAliasMemoryService(aliasesFile));

            Assert.True(dispatcherAfterRestart.Execute("павуза"));
            Assert.Equal(1, mediaAfterRestart.PauseCount);

            var disabledDispatcher = CreateDispatcher(
                media: new FakeMusicMediaService(),
                voiceAliases: new VoiceAliasMemoryService(aliasesFile),
                fuzzyEnabledProvider: () => false);
            Assert.False(disabledDispatcher.Execute("павуза"));
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch { }
        }
    }

    private sealed class RecordingBubblePresenter : ISpeechBubblePresenter
    {
        public string? LastMessage { get; private set; }
        public string? LastHeader { get; private set; }

        public Func<(double Left, double Top, double Width, double Height)>? PositionProvider { get; set; }

        public bool HasActivePriorityMessage(DateTimeOffset? nowUtc = null) => false;

        public void Show(
            string message,
            string? header = null,
            string? status = null,
            int displaySeconds = 4,
            SpeechBubblePriority priority = SpeechBubblePriority.Command)
        {
            LastMessage = message;
            LastHeader = header;
        }

        public void UpdatePosition(double left, double top, double width, double height) { }

        public void Close() { }
    }

    private sealed class FakeVolumeService : ISystemVolumeService
    {
        public int Volume { get; set; }
        public bool Muted { get; set; }

        public int GetVolumePercent() => Volume;
        public bool IsMuted() => Muted;
        public void SetMute(bool mute) => Muted = mute;
        public int SetVolume(int percent) => Volume = Math.Clamp(percent, 0, 100);
        public int ChangeVolume(int deltaPercent) => Volume = Math.Clamp(Volume + deltaPercent, 0, 100);
    }

    private sealed class FakePowerService : ISystemPowerService
    {
        public string? LastAction { get; private set; }
        public void Shutdown() => LastAction = "shutdown";
        public void Restart() => LastAction = "restart";
        public bool Lock() { LastAction = "lock"; return true; }
    }

    private sealed class FakeProgramLauncher : IProgramLauncherService
    {
        public List<ProgramCandidate> Candidates { get; } =
        [
            new("Google Chrome", @"C:\chrome.exe", "Пуск"),
            new("Chrome Canary", @"C:\canary.exe", "Пуск"),
            new("Chrome Remote Desktop", @"C:\crd.exe", "AppPaths")
        ];
        public ProgramCandidate? Launched { get; private set; }
        public List<ProgramCandidate> LaunchedAll { get; } = [];
        public HashSet<string> ThrowFor { get; } = new(StringComparer.OrdinalIgnoreCase);
        public IReadOnlyList<ProgramCandidate> SearchTopMatches(string query, int limit = 5) =>
            Candidates.Where(c => c.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(limit).ToList();
        public void Launch(ProgramCandidate candidate)
        {
            if (ThrowFor.Contains(candidate.DisplayName)) throw new InvalidOperationException("Launch failed.");
            Launched = candidate;
            LaunchedAll.Add(candidate);
        }
    }

    private sealed class FakeProcessKiller : IProcessKillerService
    {
        public List<ProcessCandidate> Candidates { get; } =
        [
            new("notepad", "Безымянный — Блокнот", 1, [101]),
            new("notepad++", "Notepad++", 2, [201, 202])
        ];
        public ProcessCandidate? Killed { get; private set; }
        public IReadOnlyList<ProcessCandidate> SearchTopMatches(string query, int limit = 5) =>
            Candidates.Where(c => c.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase)).Take(limit).ToList();
        public int Kill(ProcessCandidate candidate) { Killed = candidate; return candidate.ProcessCount; }
    }

    private sealed class FakeMusicMediaService : IMusicMediaService
    {
        public event Action? TrackChanged { add { } remove { } }
        public MusicProvider Provider { get; set; } = MusicProvider.Spotify;
        public int PlayCount { get; private set; }
        public int PauseCount { get; private set; }
        public int NextCount { get; private set; }
        public int PrevCount { get; private set; }
        public string? LastSearchQuery { get; private set; }
        public void Play() => PlayCount++;
        public void Pause() => PauseCount++;
        public void NextTrack() => NextCount++;
        public void PreviousTrack() => PrevCount++;
        public bool SearchAndPlay(string query) { LastSearchQuery = query; return true; }
        public Task<MusicTrackInfo?> GetCurrentTrackAsync() => Task.FromResult<MusicTrackInfo?>(null);
    }

    private sealed class FakeRegistryAuditService : IRegistryAuditService
    {
        public int ScanCount { get; private set; }
        public Task<IReadOnlyList<RegistryIssue>> ScanAsync()
        {
            ScanCount++;
            return Task.FromResult<IReadOnlyList<RegistryIssue>>([]);
        }
        public IReadOnlyList<RegistryIssue> Scan() { ScanCount++; return []; }
    }

    private sealed class FakeTempCleanupService : ITempCleanupService
    {
        public int CleanCount { get; private set; }
        public Task<TempCleanupResult> CleanAsync(IReadOnlyList<string>? targetDirectories = null)
        {
            CleanCount++;
            return Task.FromResult(new TempCleanupResult(0, 0, 0, 0, []));
        }
    }

    [Theory]
    [InlineData("запусти chrome", "2", "Chrome Canary")]
    [InlineData("открой chrome", "первый", "Google Chrome")]
    [InlineData("launch chrome", "3", "Chrome Remote Desktop")]
    public void Execute_LaunchCommand_WaitsForSelectionAndLaunchesChosenProgram(string cmd, string choice, string expected)
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute(cmd));
        Assert.True(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);

        Assert.True(dispatcher.Execute(choice));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Equal(expected, launcher.Launched?.DisplayName);
    }

    [Fact]
    public void Execute_LaunchAndKillCommands_CancelClearsPendingSelection()
    {
        var launcher = new FakeProgramLauncher();
        var killer = new FakeProcessKiller();
        var dispatcher = CreateDispatcher(programLauncher: launcher, processKiller: killer);

        Assert.True(dispatcher.Execute("запусти chrome"));
        Assert.True(dispatcher.HasPendingSelection);
        Assert.True(dispatcher.Execute("отмена"));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);

        Assert.True(dispatcher.Execute("убей notepad"));
        Assert.True(dispatcher.HasPendingSelection);
        Assert.True(dispatcher.TryHandlePendingSelectionInput("два"));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Equal("notepad++", killer.Killed?.ProcessName);
    }

    [Fact]
    public void Execute_BareZapustiWithoutArgument_RemainsPlayCommand()
    {
        var launcher = new FakeProgramLauncher();
        var media = new FakeMusicMediaService();
        var dispatcher = CreateDispatcher(media: media, programLauncher: launcher);

        Assert.True(dispatcher.Execute("запусти"));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);
        Assert.Equal(1, media.PlayCount);
    }

    [Fact]
    public void Execute_MediaControlCommands_InvokeFakeMediaService()
    {
        var media = new FakeMusicMediaService();
        var dispatcher = CreateDispatcher(media: media);

        Assert.True(dispatcher.Execute("пауза"));
        Assert.True(dispatcher.Execute("играй"));
        Assert.True(dispatcher.Execute("следующий трек"));
        Assert.True(dispatcher.Execute("предыдущий"));

        Assert.Equal(1, media.PauseCount);
        Assert.Equal(1, media.PlayCount);
        Assert.Equal(1, media.NextCount);
        Assert.Equal(1, media.PrevCount);
    }

    [Theory]
    [InlineData("1.", "Google Chrome")]
    [InlineData("Первый.", "Google Chrome")]
    [InlineData("Первое!", "Google Chrome")]
    [InlineData("Раз", "Google Chrome")]
    [InlineData("2-й", "Chrome Canary")]
    [InlineData("2-ой.", "Chrome Canary")]
    [InlineData("Второе.", "Chrome Canary")]
    [InlineData("№ 2", "Chrome Canary")]
    [InlineData("Номер 2.", "Chrome Canary")]
    [InlineData("Вариант номер два!", "Chrome Canary")]
    [InlineData("Второй вариант", "Chrome Canary")]
    [InlineData("Давай второй", "Chrome Canary")]
    [InlineData("Запусти 2", "Chrome Canary")]
    [InlineData("Открой первый", "Google Chrome")]
    [InlineData("Выбираю 3.", "Chrome Remote Desktop")]
    [InlineData("Под номером три", "Chrome Remote Desktop")]
    [InlineData("3rd.", "Chrome Remote Desktop")]
    [InlineData("Third", "Chrome Remote Desktop")]
    public void TryHandlePendingSelectionInput_LaunchVoiceVariantsAndPunctuation_LaunchesExpectedProgram(
        string voiceInput,
        string expected)
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute("запусти chrome"));
        Assert.True(dispatcher.TryHandlePendingSelectionInput(voiceInput));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Equal(expected, launcher.Launched?.DisplayName);
    }

    [Theory]
    [InlineData("Отмена.")]
    [InlineData("Не надо!")]
    [InlineData("ноль")]
    [InlineData("Ну, отмена.")]
    public void TryHandlePendingSelectionInput_CancelVariantsWithPunctuation_CancelsSelection(string cancelInput)
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute("запусти chrome"));
        Assert.True(dispatcher.TryHandlePendingSelectionInput(cancelInput));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);
    }

    [Theory]
    [InlineData("2.", "notepad++")]
    [InlineData("Второй вариант.", "notepad++")]
    [InlineData("Убей 2", "notepad++")]
    [InlineData("Закрой первый", "notepad")]
    public void TryHandlePendingSelectionInput_KillVoiceVariants_KillsExpectedProcess(
        string voiceInput,
        string expectedProcess)
    {
        var killer = new FakeProcessKiller();
        var dispatcher = CreateDispatcher(processKiller: killer);

        Assert.True(dispatcher.Execute("убей notepad"));
        Assert.True(dispatcher.TryHandlePendingSelectionInput(voiceInput));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Equal(expectedProcess, killer.Killed?.ProcessName);
    }

    [Theory]
    [InlineData("у меня два монитора")]
    [InlineData("запусти 7zip")]
    [InlineData("в первом раунде")]
    public void TryHandlePendingSelectionInput_UnrelatedSpeechWithNumbers_ReturnsFalseAndKeepsSelection(string noise)
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute("запусти chrome"));
        Assert.False(dispatcher.TryHandlePendingSelectionInput(noise));
        Assert.True(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);
    }

    [Fact]
    public void TryHandlePendingSelectionInput_OutOfRangeIndex_KeepsPendingSelection()
    {
        var launcher = new FakeProgramLauncher();
        var dispatcher = CreateDispatcher(programLauncher: launcher);

        Assert.True(dispatcher.Execute("запусти chrome"));
        Assert.True(dispatcher.TryHandlePendingSelectionInput("5."));
        Assert.True(dispatcher.HasPendingSelection);
        Assert.Null(launcher.Launched);
    }

    [Theory]
    [InlineData("уйди")]
    [InlineData("Уходи")]
    [InlineData("выход")]
    [InlineData("закройся")]
    [InlineData("пока")]
    [InlineData("exit")]
    [InlineData("quit")]
    [InlineData("bye")]
    public void Execute_ExitCommandWithAliases_InvokesShutdownAndReturnsTrue(string input)
    {
        bool shutdownInvoked = false;
        var dispatcher = CreateDispatcher(shutdownApp: () => shutdownInvoked = true);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.True(shutdownInvoked);
    }

    [Theory]
    [InlineData("браузер кэш", BrowserCleanupTargets.Cache)]
    [InlineData("браузер история", BrowserCleanupTargets.History)]
    [InlineData("браузер данные", BrowserCleanupTargets.Autofill)]
    [InlineData("браузер кэш/история/данные", BrowserCleanupTargets.All)]
    [InlineData("браузер всё", BrowserCleanupTargets.All)]
    [InlineData("очисти браузер", BrowserCleanupTargets.All)]
    [InlineData("кэш браузера", BrowserCleanupTargets.Cache)]
    [InlineData("история браузера", BrowserCleanupTargets.History)]
    [InlineData("автозаполнение браузера", BrowserCleanupTargets.Autofill)]
    [InlineData("browser cache", BrowserCleanupTargets.Cache)]
    [InlineData("browser history", BrowserCleanupTargets.History)]
    [InlineData("browser autofill", BrowserCleanupTargets.Autofill)]
    public void Execute_BrowserCleanupCommandWithAliases_InvokesBrowserCleanupWithExpectedTargets(
        string input,
        BrowserCleanupTargets expectedTargets)
    {
        var fakeBrowserCleanup = new FakeBrowserCleanupService();
        var dispatcher = CreateDispatcher(browserCleanup: fakeBrowserCleanup);

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedTargets, fakeBrowserCleanup.LastTargets);
    }

    [Fact]
    public void Execute_BrowserCommandWithInvalidArgument_ReturnsFalseWithoutCleaning()
    {
        var fakeBrowserCleanup = new FakeBrowserCleanupService();
        var dispatcher = CreateDispatcher(browserCleanup: fakeBrowserCleanup);

        bool result = dispatcher.Execute("браузер неизвестно");

        Assert.False(result);
        Assert.Null(fakeBrowserCleanup.LastTargets);
    }

    private sealed class FakeBrowserCleanupService : IBrowserCleanupService
    {
        public BrowserCleanupTargets? LastTargets { get; private set; }

        public Task<BrowserCleanupResult> CleanAsync(BrowserCleanupTargets targets)
        {
            LastTargets = targets;
            return Task.FromResult(new BrowserCleanupResult(targets, 3, 1, 0, 1024, ["Google Chrome"]));
        }
    }

    private sealed class RecordingUrlOpener : IExternalUrlOpenerService
    {
        public string? LastOpenedUrl { get; private set; }

        public void Open(string url) => LastOpenedUrl = url;
    }

    private sealed class FakeYouTubeService : IYouTubeService
    {
        public string? LastQuery { get; private set; }
        public List<YouTubeVideoCandidate> Results { get; } =
        [
            new("vid1", "Первый ролик", "Channel 1", "3:10", "https://www.youtube.com/watch?v=vid1"),
            new("vid2", "Второй ролик", "Channel 2", "5:20", "https://www.youtube.com/watch?v=vid2"),
            new("vid3", "Третий ролик", "Channel 3", "10:05", "https://www.youtube.com/watch?v=vid3"),
            new("vid4", "Четвёртый ролик", "Channel 4", "1:45", "https://www.youtube.com/watch?v=vid4"),
            new("vid5", "Пятый ролик", "Channel 5", "8:00", "https://www.youtube.com/watch?v=vid5")
        ];

        public Task<IReadOnlyList<YouTubeVideoCandidate>> SearchTopVideosAsync(
            string query,
            int limit = 5,
            CancellationToken ct = default)
        {
            LastQuery = query;
            return Task.FromResult<IReadOnlyList<YouTubeVideoCandidate>>(Results.Take(limit).ToList());
        }
    }

    [Theory]
    [InlineData("ютуб", YouTubeService.HomeUrl)]
    [InlineData("YouTube", YouTubeService.HomeUrl)]
    [InlineData("открой ютуб", YouTubeService.HomeUrl)]
    [InlineData("ютуб история", YouTubeService.HistoryUrl)]
    [InlineData("история ютуб", YouTubeService.HistoryUrl)]
    [InlineData("открой историю ютуба", YouTubeService.HistoryUrl)]
    [InlineData("youtube history", YouTubeService.HistoryUrl)]
    public void Execute_YouTubeNavigationCommands_OpenExpectedUrl(string input, string expectedUrl)
    {
        var opener = new RecordingUrlOpener();
        var dispatcher = CreateDispatcher(urlOpener: opener, youTube: new FakeYouTubeService());

        bool result = dispatcher.Execute(input);

        Assert.True(result);
        Assert.Equal(expectedUrl, opener.LastOpenedUrl);
        Assert.False(dispatcher.HasPendingSelection);
    }

    [Theory]
    [InlineData("ютуб котики", "котики", "2", "https://www.youtube.com/watch?v=vid2")]
    [InlineData("найди на ютубе C# уроки", "C# уроки", "третий", "https://www.youtube.com/watch?v=vid3")]
    [InlineData("youtube lofi", "lofi", "открой 5", "https://www.youtube.com/watch?v=vid5")]
    public void Execute_YouTubeSearchCommand_ProposesFiveOptionsAndOpensSelectedVideo(
        string command,
        string expectedQuery,
        string selectionInput,
        string expectedVideoUrl)
    {
        var opener = new RecordingUrlOpener();
        var fakeYouTube = new FakeYouTubeService();
        var dispatcher = CreateDispatcher(urlOpener: opener, youTube: fakeYouTube);

        Assert.True(dispatcher.Execute(command));
        Assert.Equal(expectedQuery, fakeYouTube.LastQuery);
        Assert.True(dispatcher.HasPendingSelection);
        Assert.Null(opener.LastOpenedUrl);

        Assert.True(dispatcher.Execute(selectionInput));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Equal(expectedVideoUrl, opener.LastOpenedUrl);
    }

    [Fact]
    public void Execute_YouTubeSearchCancel_ClearsPendingSelectionWithoutOpening()
    {
        var opener = new RecordingUrlOpener();
        var dispatcher = CreateDispatcher(urlOpener: opener, youTube: new FakeYouTubeService());

        Assert.True(dispatcher.Execute("ютуб музыка"));
        Assert.True(dispatcher.HasPendingSelection);

        Assert.True(dispatcher.Execute("отмена"));
        Assert.False(dispatcher.HasPendingSelection);
        Assert.Null(opener.LastOpenedUrl);
    }

    [Fact]
    public void YouTubeService_ParseSearchResultsFromHtml_ExtractsDeduplicatedTopFiveCandidates()
    {
        const string html = """
            <html><script>var ytInitialData = {"contents":{"items":[
                {"videoRenderer":{"videoId":"id1","title":{"runs":[{"text":"Track {1} \"Live\""}]},"ownerText":{"runs":[{"text":"Ch1"}]},"lengthText":{"simpleText":"3:12"}}},
                {"videoRenderer":{"videoId":"id1","title":{"runs":[{"text":"Duplicate"}]},"lengthText":{"simpleText":"3:12"}}},
                {"videoRenderer":{"videoId":"id2","title":{"simpleText":"Video 2"},"lengthText":{"simpleText":"4:00"}}},
                {"videoRenderer":{"videoId":"id3","title":{"runs":[{"text":"Video 3"}]},"lengthText":{"simpleText":"5:00"}}},
                {"videoRenderer":{"videoId":"id4","title":{"runs":[{"text":"Video 4"}]},"lengthText":{"simpleText":"6:00"}}},
                {"videoRenderer":{"videoId":"id5","title":{"runs":[{"text":"Video 5"}]},"lengthText":{"simpleText":"7:00"}}},
                {"videoRenderer":{"videoId":"id6","title":{"runs":[{"text":"Video 6"}]},"lengthText":{"simpleText":"8:00"}}}
            ]}};</script></html>
            """;

        IReadOnlyList<YouTubeVideoCandidate> results = YouTubeService.ParseSearchResultsFromHtml(html, 5);

        Assert.Equal(5, results.Count);
        Assert.Equal("id1", results[0].VideoId);
        Assert.Equal("Track {1} \"Live\"", results[0].Title);
        Assert.Equal("Ch1", results[0].ChannelName);
        Assert.Equal("3:12", results[0].DurationText);
        Assert.Equal("https://www.youtube.com/watch?v=id1", results[0].Url);
        Assert.Equal("id5", results[4].VideoId);
    }
}
