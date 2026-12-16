using System.Collections.Frozen;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private readonly IMusicMediaService _musicMedia;
    private readonly ISpeechBubblePresenter _bubble;
    private readonly ISoundPlayer? _sound;
    private readonly IExternalUrlOpenerService _urlOpener;
    private readonly Func<Task<string>>? _checkUpdates;
    private readonly IRegistryAuditService _registryAudit;
    private readonly ITempCleanupService _tempCleanup;
    private readonly ISystemVolumeService _volume;
    private readonly ISystemPowerService _power;
    private readonly IProgramLauncherService _programLauncher;
    private readonly IProcessKillerService _processKiller;
    private readonly IBrowserCleanupService _browserCleanup;
    private readonly IYouTubeService _youTube;
    private readonly IFocusModeService? _focusMode;
    private readonly IPerformanceService? _performance;
    private readonly Action<string>? _onDetailedOutput;
    private readonly Action? _shutdownApp;
    private readonly Action<SystemPowerAction, Action>? _executePowerWithAnimation;
    private readonly Func<IReadOnlyList<LaunchPreset>>? _launchPresetsProvider;
    private readonly IReminderService? _reminders;
    private readonly ICalendarService? _calendar;
    private readonly Func<PlannerAlertResponse, TimeSpan, bool>? _plannerAlertHandler;
    private readonly Action? _openPlanner;
    private readonly Func<DateTime> _plannerClock;
    private readonly IVoiceAliasMemoryService? _voiceAliases;
    private readonly Func<bool>? _fuzzyMatchingEnabledProvider;
    private readonly Lock _selectionLock = new();
    private PendingSelection? _pendingSelection;

    private enum PendingSelectionKind
    {
        Launch,
        Kill,
        YouTube,
        ReminderDelete,
        CalendarDelete
    }

    private sealed record PlannerSelectionItem(Guid Id, string Title, string Label);

    private sealed record PendingSelection(
        PendingSelectionKind Kind,
        IReadOnlyList<ProgramCandidate>? LaunchItems,
        IReadOnlyList<ProcessCandidate>? KillItems,
        IReadOnlyList<YouTubeVideoCandidate>? YouTubeItems,
        DateTime ExpiresAtUtc,
        IReadOnlyList<PlannerSelectionItem>? PlannerItems = null);

    private static readonly TimeSpan SelectionTimeout = TimeSpan.FromSeconds(30);
    private const int DefaultVolumeStep = 10;

    private static FrozenSet<string> FreezeSet(params string[] values) =>
        values.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> PauseAliases =
        FreezeSet("пауза", "стоп", "останови", "останови музыку", "приостанови", "замолчи", "pause", "stop");

    private static readonly FrozenSet<string> PlayAliases =
        FreezeSet("играй", "плей", "продолжи", "включи музыку", "запусти", "возобнови", "play", "resume");

    private static readonly FrozenSet<string> NextAliases =
        FreezeSet("следующий", "следующий трек", "следующая песня", "дальше", "вперед", "скип", "next", "skip");

    private static readonly FrozenSet<string> PrevAliases =
        FreezeSet("предыдущий", "предыдущий трек", "предыдущая песня", "назад", "верни", "previous", "prev", "back");

    private static readonly FrozenSet<string> UpdateAliases =
        FreezeSet("обновление", "обнови", "обновись", "проверь обновления", "проверить обновления", "update", "check updates");

    private static readonly FrozenSet<string> RegistryAliases =
        FreezeSet("реестр", "проверь реестр", "аудит реестра", "битые пути", "registry");

    private static readonly FrozenSet<string> CleanupAliases =
        FreezeSet("отчистить", "очистить", "очистка", "очисти", "удали временные файлы", "clean", "cleanup", "clear temp");

    private static readonly FrozenSet<string> ExitAliases =
        FreezeSet("уйди", "уходи", "выход", "выйди", "закройся", "заверши работу", "пока", "до свидания", "exit", "quit", "bye", "goodbye");

    private static readonly FrozenSet<string> BrowserCleanAllExactAliases =
        FreezeSet("очисти браузер", "очистить браузер", "почисти браузер", "очистка браузера", "clear browser", "clean browser");

    private static readonly FrozenSet<string> BrowserCacheExactAliases =
        FreezeSet("кэш браузера", "кеш браузера", "очисти кэш браузера", "очисти кеш браузера", "удали кэш браузера", "удали кеш браузера", "browser cache");

    private static readonly FrozenSet<string> BrowserHistoryExactAliases =
        FreezeSet("история браузера", "историю браузера", "очисти историю браузера", "удали историю браузера", "очисти историю", "удали историю", "browser history");

    private static readonly FrozenSet<string> BrowserAutofillExactAliases =
        FreezeSet("данные браузера", "автозаполнение браузера", "очисти данные браузера", "очисти автозаполнение", "удали автозаполнение", "browser autofill", "browser data");

    private static readonly FrozenSet<string> MuteAliases =
        FreezeSet("замуть", "замутить", "мут", "выключи звук", "без звука", "тихо", "mute");

    private static readonly FrozenSet<string> UnmuteAliases =
        FreezeSet("размуть", "размутить", "анмут", "включи звук", "верни звук", "unmute");

    private static readonly FrozenSet<string> VolumeUpExactAliases =
        FreezeSet("громче", "прибавь громкость", "увеличь громкость", "громкость больше", "громкость вверх", "volume up");

    private static readonly FrozenSet<string> VolumeDownExactAliases =
        FreezeSet("тише", "убавь громкость", "уменьши громкость", "громкость меньше", "громкость вниз", "volume down");

    private static readonly FrozenSet<string> FocusAliases =
        FreezeSet("фокус", "режим фокус", "фокус режим", "тишина", "focus", "dnd");

    private static readonly FrozenSet<string> FocusOnAliases =
        FreezeSet("включи фокус", "включить фокус", "фокус вкл", "не беспокоить", "focus on");

    private static readonly FrozenSet<string> FocusOffAliases =
        FreezeSet("выключи фокус", "выключить фокус", "сними фокус", "снять фокус", "фокус выкл", "паника", "focus off");

    private static readonly FrozenSet<string> PerformanceAliases =
        FreezeSet("нагрузка", "нагрузку", "телеметрия", "загрузка", "производительность", "perf", "performance");

    private static readonly FrozenSet<string> CancelAliases =
        FreezeSet("отмена", "отменить", "отбой", "стоп", "не надо", "нет", "0", "ноль", "нуль", "cancel", "abort", "zero");

    private static readonly FrozenSet<string> YouTubeHomeAliases =
        FreezeSet("ютуб", "youtube", "ютуб главная", "youtube главная", "открой ютуб", "открыть ютуб", "открой youtube", "открыть youtube");

    private static readonly FrozenSet<string> YouTubeHistoryAliases =
        FreezeSet(
            "ютуб история",
            "ютуб историю",
            "история ютуб",
            "история ютуба",
            "ютуб история просмотров",
            "история просмотров ютуб",
            "история просмотров ютуба",
            "открой историю ютуб",
            "открой историю ютуба",
            "открой ютуб история",
            "открыть историю ютуб",
            "открыть историю ютуба",
            "youtube history",
            "yt history");

    private static readonly string[] GoogleSearchPrefixes =
        ["гугл ", "загугли ", "погугли ", "найди в гугле ", "найди в google ", "поиск в гугле ", "google "];

    private static readonly string[] YouTubeSearchPrefixes =
        ["ютуб ", "youtube ", "найди на ютубе ", "найди в ютубе ", "найти на ютубе ", "найти в ютубе ", "найди на youtube ", "найди в youtube ", "поиск на ютубе ", "поиск в ютубе "];

    private static readonly string[] SearchPrefixes =
        ["найди трек ", "найди песню ", "включи трек ", "включи песню ", "найди ", "search "];

    private static readonly string[] BrowserPrefixes =
        ["браузер ", "очисти браузер ", "очистить браузер ", "почисти браузер ", "удали из браузера ", "browser "];

    private static readonly string[] VolumeUpPrefixes =
        ["громче на ", "прибавь громкость на ", "увеличь громкость на ", "прибавь на ", "увеличь на ", "громкость больше на ", "больше на ", "volume up "];

    private static readonly string[] VolumeDownPrefixes =
        ["тише на ", "убавь громкость на ", "уменьши громкость на ", "убавь на ", "уменьши на ", "громкость меньше на ", "меньше на ", "volume down "];

    private static readonly string[] VolumeSetPrefixes =
        ["установи громкость на ", "установи громкость ", "поставь громкость на ", "поставь громкость ", "сделай громкость ", "громкость на ", "громкость ", "volume "];

    private static readonly string[] PowerPrefixes = ["питание ", "система ", "power "];
    private static readonly string[] LaunchPrefixes =
        ["запусти ", "запустить ", "открой ", "открыть ", "включи программу ", "старт ", "launch ", "start ", "open ", "run "];
    private static readonly string[] LaunchPresetPrefixes =
        ["быстрый запуск пресета ", "быстрый запуск ", "запусти пресет ", "запусти присет ", "пресет ", "присет ", "quick launch "];
    private static readonly string[] KillPrefixes =
        ["убей ", "убить ", "закрой ", "закрыть ", "заверши ", "завершить ", "выруби ", "прибей ", "kill ", "close ", "terminate "];

    private static readonly FrozenDictionary<string, int> SelectionNumberWords =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["один"] = 1, ["одна"] = 1, ["одно"] = 1, ["раз"] = 1, ["первый"] = 1, ["первая"] = 1, ["первую"] = 1, ["первое"] = 1, ["первого"] = 1, ["one"] = 1, ["first"] = 1,
            ["два"] = 2, ["две"] = 2, ["второй"] = 2, ["вторая"] = 2, ["вторую"] = 2, ["второе"] = 2, ["второго"] = 2, ["two"] = 2, ["second"] = 2,
            ["три"] = 3, ["третий"] = 3, ["третья"] = 3, ["третью"] = 3, ["третье"] = 3, ["третьего"] = 3, ["three"] = 3, ["third"] = 3,
            ["четыре"] = 4, ["четвертый"] = 4, ["четвёртый"] = 4, ["четвертая"] = 4, ["четвёртая"] = 4, ["четвертую"] = 4, ["четвёртую"] = 4, ["четвертое"] = 4, ["четвёртое"] = 4, ["четвертого"] = 4, ["четвёртого"] = 4, ["four"] = 4, ["fourth"] = 4,
            ["пять"] = 5, ["пятый"] = 5, ["пятая"] = 5, ["пятую"] = 5, ["пятое"] = 5, ["пятого"] = 5, ["five"] = 5, ["fifth"] = 5
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public bool HasPendingSelection
    {
        get
        {
            lock (_selectionLock)
            {
                if (_pendingSelection == null) return false;
                if (DateTime.UtcNow <= _pendingSelection.ExpiresAtUtc) return true;
                _pendingSelection = null;
                return false;
            }
        }
    }

    public CommandDispatcher(
        IMusicMediaService musicMedia,
        ISpeechBubblePresenter bubble,
        IRegistryAuditService registryAudit,
        ITempCleanupService tempCleanup,
        ISystemVolumeService volume,
        ISystemPowerService power,
        IProgramLauncherService programLauncher,
        IProcessKillerService processKiller,
        IBrowserCleanupService browserCleanup,
        ISoundPlayer? sound = null,
        IExternalUrlOpenerService? urlOpener = null,
        Func<Task<string>>? checkUpdates = null,
        Action<string>? onDetailedOutput = null,
        Action? shutdownApp = null,
        Action<SystemPowerAction, Action>? executePowerWithAnimation = null,
        IYouTubeService? youTube = null,
        IFocusModeService? focusMode = null,
        IPerformanceService? performance = null,
        Func<IReadOnlyList<LaunchPreset>>? launchPresetsProvider = null,
        IReminderService? reminders = null,
        ICalendarService? calendar = null,
        Func<PlannerAlertResponse, TimeSpan, bool>? plannerAlertHandler = null,
        Action? openPlanner = null,
        Func<DateTime>? plannerClock = null,
        IVoiceAliasMemoryService? voiceAliases = null,
        Func<bool>? fuzzyMatchingEnabledProvider = null)
    {
        _musicMedia = musicMedia ?? throw new ArgumentNullException(nameof(musicMedia));
        _bubble = bubble ?? throw new ArgumentNullException(nameof(bubble));
        _registryAudit = registryAudit ?? throw new ArgumentNullException(nameof(registryAudit));
        _tempCleanup = tempCleanup ?? throw new ArgumentNullException(nameof(tempCleanup));
        _volume = volume ?? throw new ArgumentNullException(nameof(volume));
        _power = power ?? throw new ArgumentNullException(nameof(power));
        _programLauncher = programLauncher ?? throw new ArgumentNullException(nameof(programLauncher));
        _processKiller = processKiller ?? throw new ArgumentNullException(nameof(processKiller));
        _browserCleanup = browserCleanup ?? throw new ArgumentNullException(nameof(browserCleanup));
        _youTube = youTube ?? throw new ArgumentNullException(nameof(youTube));
        _focusMode = focusMode;
        _performance = performance;
        _launchPresetsProvider = launchPresetsProvider;
        _reminders = reminders;
        _calendar = calendar;
        _plannerAlertHandler = plannerAlertHandler;
        _openPlanner = openPlanner;
        _plannerClock = plannerClock ?? (() => DateTime.Now);
        _voiceAliases = voiceAliases;
        _fuzzyMatchingEnabledProvider = fuzzyMatchingEnabledProvider;
        _sound = sound;
        _urlOpener = urlOpener ?? throw new ArgumentNullException(nameof(urlOpener));
        _checkUpdates = checkUpdates;
        _onDetailedOutput = onDetailedOutput;
        _shutdownApp = shutdownApp;
        _executePowerWithAnimation = executePowerWithAnimation;
    }

    public bool Execute(string commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText)) return false;

        string trimmed = commandText.Trim();
        string cmd = VoiceTextNormalizer.Normalize(trimmed);

        if (TryHandlePendingSelectionInput(trimmed)) return true;
        if (TryHandlePendingConfirmationInput(cmd)) return true;

        lock (_selectionLock) { _pendingSelection = null; }
        ClearPendingConfirmation();

        if (PauseAliases.Contains(cmd)) return ExecuteMusicAction(_musicMedia.Pause, CapriPhrases.MediaPaused, "[CMD::PAUSE]");
        if (PlayAliases.Contains(cmd)) return ExecuteMusicAction(_musicMedia.Play, CapriPhrases.MediaPlayed, "[CMD::PLAY]");
        if (NextAliases.Contains(cmd)) return ExecuteMusicAction(_musicMedia.NextTrack, CapriPhrases.MediaNext, "[CMD::NEXT]");
        if (PrevAliases.Contains(cmd)) return ExecuteMusicAction(_musicMedia.PreviousTrack, CapriPhrases.MediaPrev, "[CMD::PREV]");

        if (UpdateAliases.Contains(cmd)) return HandleUpdateCommand();

        if (TryHandleFocusCommand(cmd, out bool focusHandled)) return focusHandled;
        if (PerformanceAliases.Contains(cmd)) return HandlePerformanceCommand();

        if (RegistryAliases.Contains(cmd)) return HandleRegistryCommand();
        if (CleanupAliases.Contains(cmd)) return HandleCleanupCommand();

        if (ExitAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.ExitApp, "[CMD::EXIT]", "BYE", 2);
            _shutdownApp?.Invoke();
            return true;
        }

        if (TryHandleBrowserCleanupCommand(cmd, out bool browserHandled)) return browserHandled;
        if (TryHandleVolumeCommand(cmd, out bool volumeHandled)) return volumeHandled;
        if (TryHandlePowerCommand(cmd, out bool powerHandled)) return powerHandled;
        if (TryHandleYouTubeCommand(trimmed, cmd, out bool youTubeHandled)) return youTubeHandled;
        if (TryHandlePlannerCommand(trimmed, cmd, out bool plannerHandled)) return plannerHandled;
        if (TryHandleLaunchPresetCommand(trimmed, out bool presetHandled)) return presetHandled;
        if (TryHandleLaunchCommand(trimmed, out bool launchHandled)) return launchHandled;
        if (TryHandleKillCommand(trimmed, out bool killHandled)) return killHandled;
        if (TryHandleConversationCommand(cmd, out bool conversationHandled)) return conversationHandled;
        if (TryHandleGoogleSearch(trimmed)) return true;
        if (TryHandleMusicSearch(cmd)) return true;

        if (TryHandleFuzzyCommand(cmd, out bool fuzzyHandled)) return fuzzyHandled;

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.UnknownCommand(commandText), "[CMD::UNKNOWN]", "RETRY", 3);
        return false;
    }

    private bool TryHandleFocusCommand(string cmd, out bool handled)
    {
        handled = true;
        if (_focusMode is null) return false;

        if (FocusOnAliases.Contains(cmd))
        {
            _focusMode.SetEnabled(true);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.FocusModeOn, "[FOCUS]", "ON", 3);
            return true;
        }

        if (FocusOffAliases.Contains(cmd))
        {
            _focusMode.SetEnabled(false);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.FocusModeOff, "[FOCUS]", "OFF", 3);
            return true;
        }

        if (!FocusAliases.Contains(cmd)) return false;

        bool enabled = _focusMode.Toggle();
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(enabled ? CapriPhrases.FocusModeOn : CapriPhrases.FocusModeOff,
            "[FOCUS]", enabled ? "ON" : "OFF", 3);
        return true;
    }

    private bool HandlePerformanceCommand()
    {
        if (_performance is null) return false;

        _sound?.Play(SoundEffect.CmdOk);
        PerformanceSnapshot snapshot = _performance.GetSnapshot();
        string summary = PerformanceService.FormatSummary(snapshot);
        _bubble.Show(CapriPhrases.PerformanceSummary(summary), "[CMD::PERF]",
            snapshot.IsOverheated ? "HOT" : "OK", 4);
        _onDetailedOutput?.Invoke($"[PERF] {summary}");
        return true;
    }

    private bool ExecuteMusicAction(Action action, string phrase, string header)
    {
        action();
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(phrase, header, "DONE", 3);
        return true;
    }

    private bool HandleRegistryCommand()
    {
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.RegistryScanning, "[CMD::REGISTRY]", "SCANNING", 3);
        _ = RunRegistryAuditAsync();
        return true;
    }

    private bool HandleCleanupCommand()
    {
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.TempCleaning, "[CMD::CLEANUP]", "CLEANING", 3);
        _ = RunTempCleanupAsync();
        return true;
    }

    private bool HandleUpdateCommand()
    {
        if (_checkUpdates == null)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.UpdateUnavailable, "[CMD::UPDATE]", "UNAVAILABLE", 3);
            return false;
        }

        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.UpdateChecking, "[CMD::UPDATE]", "CHECKING", 3);
        _ = RunUpdateCheckAsync();
        return true;
    }

    private bool TryHandleGoogleSearch(string trimmed)
    {
        string? query = ExtractPrefixArgument(trimmed, GoogleSearchPrefixes);
        if (query == null) return false;

        string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
        try
        {
            _urlOpener.Open(url);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.GoogleSearch(query), "[CMD::GOOGLE]", "BROWSER", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.GoogleSearchFailed(query), "[CMD::ERROR]", "FAILED", 4);
        }
        return true;
    }

    private bool TryHandleMusicSearch(string cmd)
    {
        string? query = ExtractPrefixArgument(cmd, SearchPrefixes, StringComparison.Ordinal);
        if (query == null) return false;

        bool ok = _musicMedia.SearchAndPlay(query);
        const string badge = "SPOTIFY";
        if (ok)
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MusicSearch(query, _musicMedia.Provider), "[CMD::SEARCH]", badge, 4);
        }
        else
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.MusicSearchFailed(query, _musicMedia.Provider), "[CMD::ERROR]", "FAILED", 4);
        }
        return true;
    }

    private async Task RunUpdateCheckAsync()
    {
        if (_checkUpdates == null) return;
        try
        {
            string status = await _checkUpdates();
            _bubble.Show(status, "[CMD::UPDATE]", "DONE", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.UpdateCheckFailed, "[CMD::UPDATE]", "FAILED", 4);
        }
    }
}
