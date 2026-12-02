using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public class CommandDispatcher
{
    private readonly IMusicMediaService _spotify;
    private readonly ISpeechBubblePresenter _bubble;
    private readonly ISoundPlayer? _sound;
    private readonly Action<string> _openUrl;
    private readonly Func<Task<string>>? _checkUpdates;
    private readonly IRegistryAuditService _registryAudit;
    private readonly ITempCleanupService _tempCleanup;
    private readonly ISystemVolumeService _volume;
    private readonly ISystemPowerService _power;
    private readonly IProgramLauncherService _programLauncher;
    private readonly IProcessKillerService _processKiller;
    private readonly IBrowserCleanupService _browserCleanup;
    private readonly Action<string>? _onDetailedOutput;
    private readonly Action? _shutdownApp;
    private readonly Action<SystemPowerAction, Action>? _executePowerWithAnimation;
    private readonly Lock _selectionLock = new();
    private PendingSelection? _pendingSelection;

    private sealed record PendingSelection(
        bool IsKill,
        IReadOnlyList<ProgramCandidate>? LaunchItems,
        IReadOnlyList<ProcessCandidate>? KillItems,
        DateTime ExpiresAtUtc);

    private static readonly TimeSpan SelectionTimeout = TimeSpan.FromSeconds(30);

    private static readonly string[] PauseAliases =
        ["пауза", "стоп", "останови", "останови музыку", "приостанови", "замолчи", "pause", "stop"];

    private static readonly string[] PlayAliases =
        ["играй", "плей", "продолжи", "включи музыку", "запусти", "возобнови", "play", "resume"];

    private static readonly string[] NextAliases =
        ["следующий", "следующий трек", "следующая песня", "дальше", "вперед", "скип", "next", "skip"];

    private static readonly string[] PrevAliases =
        ["предыдущий", "предыдущий трек", "предыдущая песня", "назад", "верни", "previous", "prev", "back"];

    private static readonly string[] GoogleSearchPrefixes =
        ["гугл ", "загугли ", "погугли ", "найди в гугле ", "найди в google ", "поиск в гугле ", "google "];

    private static readonly string[] SearchPrefixes =
        ["найди трек ", "найди песню ", "включи трек ", "включи песню ", "найди ", "search "];

    private static readonly string[] UpdateAliases =
        ["обновление", "обнови", "обновись", "проверь обновления", "проверить обновления", "update", "check updates"];

    private static readonly string[] RegistryAliases =
        ["реестр", "проверь реестр", "аудит реестра", "битые пути", "registry"];

    private static readonly string[] CleanupAliases =
        ["отчистить", "очистить", "очистка", "очисти", "удали временные файлы", "clean", "cleanup", "clear temp"];

    private static readonly string[] ExitAliases =
        ["уйди", "уходи", "выход", "выйди", "закройся", "заверши работу", "пока", "до свидания", "exit", "quit", "bye", "goodbye"];

    private static readonly string[] BrowserPrefixes =
        ["браузер ", "очисти браузер ", "очистить браузер ", "почисти браузер ", "удали из браузера ", "browser "];

    private static readonly string[] BrowserCleanAllExactAliases =
        ["очисти браузер", "очистить браузер", "почисти браузер", "очистка браузера", "почистить браузер", "clear browser", "clean browser"];

    private static readonly string[] BrowserCacheExactAliases =
        ["кэш браузера", "кеш браузера", "очисти кэш браузера", "очисти кеш браузера", "удали кэш браузера", "удали кеш браузера", "browser cache"];

    private static readonly string[] BrowserHistoryExactAliases =
        ["история браузера", "историю браузера", "очисти историю браузера", "удали историю браузера", "очисти историю", "удали историю", "browser history"];

    private static readonly string[] BrowserAutofillExactAliases =
        ["данные браузера", "автозаполнение браузера", "очисти данные браузера", "очисти автозаполнение", "удали автозаполнение", "browser autofill", "browser data"];

    private static readonly string[] MuteAliases =
        ["замуть", "замутить", "мут", "выключи звук", "без звука", "тихо", "mute"];

    private static readonly string[] UnmuteAliases =
        ["размуть", "размутить", "анмут", "включи звук", "верни звук", "unmute"];

    private static readonly string[] VolumeUpExactAliases =
        ["громче", "прибавь громкость", "увеличь громкость", "громкость больше", "громкость вверх", "volume up"];

    private static readonly string[] VolumeDownExactAliases =
        ["тише", "убавь громкость", "уменьши громкость", "громкость меньше", "громкость вниз", "volume down"];

    private static readonly string[] VolumeUpPrefixes =
        ["громче на ", "прибавь громкость на ", "увеличь громкость на ", "прибавь на ", "увеличь на ", "громкость больше на ", "больше на ", "volume up "];

    private static readonly string[] VolumeDownPrefixes =
        ["тише на ", "убавь громкость на ", "уменьши громкость на ", "убавь на ", "уменьши на ", "громкость меньше на ", "меньше на ", "volume down "];

    private static readonly string[] VolumeSetPrefixes =
        ["установи громкость на ", "установи громкость ", "поставь громкость на ", "поставь громкость ", "сделай громкость ", "громкость на ", "громкость ", "volume "];

    private static readonly string[] PowerPrefixes =
        ["питание ", "система ", "power "];

    private static readonly string[] LaunchPrefixes =
        ["запусти ", "запустить ", "открой ", "открыть ", "включи программу ", "старт ", "launch ", "start ", "open ", "run "];

    private static readonly string[] KillPrefixes =
        ["убей ", "убить ", "закрой ", "закрыть ", "заверши ", "завершить ", "выруби ", "прибей ", "kill ", "close ", "terminate "];

    private static readonly string[] CancelAliases =
        ["отмена", "отменить", "отбой", "стоп", "не надо", "нет", "0", "cancel", "abort"];

    private static readonly FrozenDictionary<string, int> SelectionNumberWords =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["один"] = 1,
        ["одна"] = 1,
        ["первый"] = 1,
        ["первая"] = 1,
        ["первую"] = 1,
        ["два"] = 2,
        ["две"] = 2,
        ["второй"] = 2,
        ["вторая"] = 2,
        ["вторую"] = 2,
        ["три"] = 3,
        ["третий"] = 3,
        ["третья"] = 3,
        ["третью"] = 3,
        ["четыре"] = 4,
        ["четвертый"] = 4,
        ["четвёртый"] = 4,
        ["четвертая"] = 4,
        ["четвёртая"] = 4,
        ["четвертую"] = 4,
        ["четвёртую"] = 4,
        ["пять"] = 5,
        ["пятый"] = 5,
        ["пятая"] = 5,
        ["пятую"] = 5
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private const int DefaultVolumeStep = 10;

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
        IMusicMediaService spotify,
        ISpeechBubblePresenter bubble,
        IRegistryAuditService registryAudit,
        ITempCleanupService tempCleanup,
        ISystemVolumeService volume,
        ISystemPowerService power,
        IProgramLauncherService programLauncher,
        IProcessKillerService processKiller,
        IBrowserCleanupService browserCleanup,
        ISoundPlayer? sound = null,
        Action<string>? openUrl = null,
        Func<Task<string>>? checkUpdates = null,
        Action<string>? onDetailedOutput = null,
        Action? shutdownApp = null,
        Action<SystemPowerAction, Action>? executePowerWithAnimation = null)
    {
        _spotify = spotify ?? throw new ArgumentNullException(nameof(spotify));
        _bubble = bubble ?? throw new ArgumentNullException(nameof(bubble));
        _registryAudit = registryAudit ?? throw new ArgumentNullException(nameof(registryAudit));
        _tempCleanup = tempCleanup ?? throw new ArgumentNullException(nameof(tempCleanup));
        _volume = volume ?? throw new ArgumentNullException(nameof(volume));
        _power = power ?? throw new ArgumentNullException(nameof(power));
        _programLauncher = programLauncher ?? throw new ArgumentNullException(nameof(programLauncher));
        _processKiller = processKiller ?? throw new ArgumentNullException(nameof(processKiller));
        _browserCleanup = browserCleanup ?? throw new ArgumentNullException(nameof(browserCleanup));
        _sound = sound;
        _openUrl = openUrl ?? OpenUrlInBrowser;
        _checkUpdates = checkUpdates;
        _onDetailedOutput = onDetailedOutput;
        _shutdownApp = shutdownApp;
        _executePowerWithAnimation = executePowerWithAnimation;
    }

    public bool Execute(string commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
        {
            return false;
        }

        string trimmed = commandText.Trim();
        string cmd = trimmed.ToLowerInvariant();

        if (TryHandlePendingSelectionInput(trimmed))
        {
            return true;
        }

        lock (_selectionLock)
        {
            _pendingSelection = null;
        }

        if (PauseAliases.Contains(cmd))
        {
            _spotify.Pause();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPaused, "[CMD::PAUSE]", "DONE", 3);
            return true;
        }

        if (PlayAliases.Contains(cmd))
        {
            _spotify.Play();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPlayed, "[CMD::PLAY]", "DONE", 3);
            return true;
        }

        if (NextAliases.Contains(cmd))
        {
            _spotify.NextTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaNext, "[CMD::NEXT]", "DONE", 3);
            return true;
        }

        if (PrevAliases.Contains(cmd))
        {
            _spotify.PreviousTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPrev, "[CMD::PREV]", "DONE", 3);
            return true;
        }

        if (UpdateAliases.Contains(cmd))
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

        if (RegistryAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.RegistryScanning, "[CMD::REGISTRY]", "SCANNING", 3);
            _ = RunRegistryAuditAsync();
            return true;
        }

        if (CleanupAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.TempCleaning, "[CMD::CLEANUP]", "CLEANING", 3);
            _ = RunTempCleanupAsync();
            return true;
        }

        if (ExitAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.ExitApp, "[CMD::EXIT]", "BYE", 2);
            _shutdownApp?.Invoke();
            return true;
        }

        if (TryHandleBrowserCleanupCommand(cmd, out bool browserHandled))
        {
            return browserHandled;
        }

        if (TryHandleVolumeCommand(cmd, out bool volumeHandled))
        {
            return volumeHandled;
        }

        if (TryHandlePowerCommand(cmd, out bool powerHandled))
        {
            return powerHandled;
        }

        if (TryHandleLaunchCommand(trimmed, out bool launchHandled))
        {
            return launchHandled;
        }

        if (TryHandleKillCommand(trimmed, out bool killHandled))
        {
            return killHandled;
        }

        foreach (var prefix in GoogleSearchPrefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string query = trimmed[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
                    try
                    {
                        _openUrl(url);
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
            }
        }

        foreach (var prefix in SearchPrefixes)
        {
            if (cmd.StartsWith(prefix, StringComparison.Ordinal))
            {
                string query = cmd[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    bool ok = _spotify.SearchAndPlay(query);
                    string badge = _spotify.Provider == Models.MusicProvider.YouTubeMusic ? "YT MUSIC" : "SPOTIFY";
                    if (ok)
                    {
                        _sound?.Play(SoundEffect.CmdOk);
                        _bubble.Show(CapriPhrases.MusicSearch(query, _spotify.Provider), "[CMD::SEARCH]", badge, 4);
                    }
                    else
                    {
                        _sound?.Play(SoundEffect.CmdError);
                        _bubble.Show(CapriPhrases.MusicSearchFailed(query, _spotify.Provider), "[CMD::ERROR]", "FAILED", 4);
                    }
                    return true;
                }
            }
        }

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.UnknownCommand(commandText), "[CMD::UNKNOWN]", "RETRY", 3);
        return false;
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

    private static void OpenUrlInBrowser(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private async Task RunRegistryAuditAsync()
    {
        try
        {
            var issues = await _registryAudit.ScanAsync();
            if (issues.Count == 0)
            {
                _bubble.Show(CapriPhrases.RegistryClean, "[CMD::REGISTRY]", "CLEAN", 4);
                _onDetailedOutput?.Invoke("[REGISTRY_AUDIT] Проблемных путей не обнаружено.");
                return;
            }

            _bubble.Show(CapriPhrases.RegistryIssuesFound(issues.Count), "[CMD::REGISTRY]", "FOUND", 5);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"[REGISTRY_AUDIT] Найдено записей: {issues.Count}");
            foreach (var issue in issues)
            {
                string tag = issue.Kind switch
                {
                    RegistryIssueKind.BrokenPath => "BROKEN",
                    RegistryIssueKind.AnomalousPath => "ANOMALY",
                    _ => "JUNK"
                };
                sb.AppendLine(CultureInfo.InvariantCulture, $"  [{tag}] {issue.RegistryPath}\\{issue.ValueName}");
                sb.AppendLine(CultureInfo.InvariantCulture, $"          Значение: {issue.RawValue}");
                sb.AppendLine(CultureInfo.InvariantCulture, $"          Причина:  {issue.Reason}");
            }
            _onDetailedOutput?.Invoke(sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.RegistryFailed, "[CMD::REGISTRY]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[REGISTRY_AUDIT::ERR] {ex.Message}");
        }
    }

    private async Task RunTempCleanupAsync()
    {
        try
        {
            var result = await _tempCleanup.CleanAsync();
            string freed = TempCleanupService.FormatSize(result.FreedBytes);
            _bubble.Show(
                CapriPhrases.TempCleanupDone(result.DeletedFiles, freed),
                "[CMD::CLEANUP]",
                "DONE",
                5);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"[TEMP_CLEANUP] Освобождено: {freed}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  Удалено файлов: {result.DeletedFiles}, папок: {result.DeletedDirectories}, пропущено (занято): {result.SkippedEntries}");
            foreach (string dir in result.TargetDirectories)
            {
                sb.AppendLine(CultureInfo.InvariantCulture, $"  Каталог: {dir}");
            }
            _onDetailedOutput?.Invoke(sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.TempCleanupFailed, "[CMD::CLEANUP]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[TEMP_CLEANUP::ERR] {ex.Message}");
        }
    }

    private bool TryHandleBrowserCleanupCommand(string cmd, out bool result)
    {
        result = false;
        BrowserCleanupTargets targets = BrowserCleanupTargets.None;
        bool matchedPrefix = false;

        if (BrowserCleanAllExactAliases.Contains(cmd))
        {
            targets = BrowserCleanupTargets.All;
        }
        else if (BrowserCacheExactAliases.Contains(cmd))
        {
            targets = BrowserCleanupTargets.Cache;
        }
        else if (BrowserHistoryExactAliases.Contains(cmd))
        {
            targets = BrowserCleanupTargets.History;
        }
        else if (BrowserAutofillExactAliases.Contains(cmd))
        {
            targets = BrowserCleanupTargets.Autofill;
        }
        else
        {
            foreach (string prefix in BrowserPrefixes)
            {
                if (cmd.StartsWith(prefix, StringComparison.Ordinal))
                {
                    matchedPrefix = true;
                    string arg = cmd[prefix.Length..].Trim();
                    targets = ParseBrowserCleanupTargets(arg);
                    break;
                }
            }
        }

        if (!matchedPrefix && targets == BrowserCleanupTargets.None)
        {
            return false;
        }

        if (targets == BrowserCleanupTargets.None)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.BrowserCleanInvalid, "[CMD::BROWSER]", "INVALID", 4);
            result = false;
            return true;
        }

        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.BrowserCleaning, "[CMD::BROWSER]", "CLEANING", 3);
        _ = RunBrowserCleanupAsync(targets);
        result = true;
        return true;
    }

    public static BrowserCleanupTargets ParseBrowserCleanupTargets(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg))
        {
            return BrowserCleanupTargets.None;
        }

        string normalized = arg.Trim().ToLowerInvariant();
        BrowserCleanupTargets targets = BrowserCleanupTargets.None;

        if (normalized.Contains("кэш", StringComparison.Ordinal)
            || normalized.Contains("кеш", StringComparison.Ordinal)
            || normalized.Contains("cache", StringComparison.Ordinal))
        {
            targets |= BrowserCleanupTargets.Cache;
        }

        if (normalized.Contains("истори", StringComparison.Ordinal)
            || normalized.Contains("history", StringComparison.Ordinal))
        {
            targets |= BrowserCleanupTargets.History;
        }

        if (normalized.Contains("данн", StringComparison.Ordinal)
            || normalized.Contains("автозаполнен", StringComparison.Ordinal)
            || normalized.Contains("autofill", StringComparison.Ordinal)
            || normalized.Contains("data", StringComparison.Ordinal))
        {
            targets |= BrowserCleanupTargets.Autofill;
        }

        if (targets == BrowserCleanupTargets.None
            && (normalized is "всё" or "все" or "all" or "полностью" or "очисти" or "очистить" or "очистка" or "clean" or "clear"))
        {
            targets = BrowserCleanupTargets.All;
        }

        return targets;
    }

    private async Task RunBrowserCleanupAsync(BrowserCleanupTargets targets)
    {
        try
        {
            var result = await _browserCleanup.CleanAsync(targets);
            if (result.FoundBrowsers.Count == 0)
            {
                _bubble.Show(CapriPhrases.BrowserCleanNoneFound, "[CMD::BROWSER]", "NONE", 4);
                _onDetailedOutput?.Invoke("[BROWSER_CLEANUP] Установленные браузеры не найдены.");
                return;
            }

            string freed = TempCleanupService.FormatSize(result.FreedBytes);
            _bubble.Show(
                CapriPhrases.BrowserCleanDone(result.FoundBrowsers.Count, result.DeletedFiles, freed),
                "[CMD::BROWSER]",
                "DONE",
                5);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine(CultureInfo.InvariantCulture, $"[BROWSER_CLEANUP] Освобождено: {freed} (режим: {targets})");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  Браузеры ({result.FoundBrowsers.Count}): {string.Join(", ", result.FoundBrowsers)}");
            sb.AppendLine(CultureInfo.InvariantCulture, $"  Удалено файлов: {result.DeletedFiles}, папок: {result.DeletedDirectories}, пропущено (занято): {result.SkippedEntries}");
            _onDetailedOutput?.Invoke(sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.BrowserCleanFailed, "[CMD::BROWSER]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[BROWSER_CLEANUP::ERR] {ex.Message}");
        }
    }

    private bool TryHandleVolumeCommand(string cmd, out bool result)
    {
        result = false;
        try
        {
            if (MuteAliases.Contains(cmd))
            {
                _volume.SetMute(true);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeMuted, "[CMD::VOLUME]", "MUTED", 3);
                result = true;
                return true;
            }

            if (UnmuteAliases.Contains(cmd))
            {
                _volume.SetMute(false);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeUnmuted(_volume.GetVolumePercent()), "[CMD::VOLUME]", "UNMUTED", 3);
                result = true;
                return true;
            }

            if (VolumeUpExactAliases.Contains(cmd))
            {
                int level = _volume.ChangeVolume(DefaultVolumeStep);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeLevel(level), "[CMD::VOLUME]", "UP", 3);
                result = true;
                return true;
            }

            if (VolumeDownExactAliases.Contains(cmd))
            {
                int level = _volume.ChangeVolume(-DefaultVolumeStep);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeLevel(level), "[CMD::VOLUME]", "DOWN", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeUpPrefixes, out int upDelta))
            {
                int level = _volume.ChangeVolume(upDelta);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeIncreased(level), "[CMD::VOLUME]", "UP", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeDownPrefixes, out int downDelta))
            {
                int level = _volume.ChangeVolume(-downDelta);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeDecreased(level), "[CMD::VOLUME]", "DOWN", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeSetPrefixes, out int target))
            {
                int level = _volume.SetVolume(target);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeSet(level), "[CMD::VOLUME]", "SET", 3);
                result = true;
                return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.VolumeFailed, "[CMD::VOLUME]", "FAILED", 3);
            result = false;
            return true;
        }

        return false;
    }

    private static bool TryMatchVolumePercentPrefix(string cmd, string[] prefixes, out int percent)
    {
        foreach (string prefix in prefixes)
        {
            if (cmd.StartsWith(prefix, StringComparison.Ordinal))
            {
                string arg = cmd[prefix.Length..].Trim();
                if (SystemVolumeService.TryParsePercent(arg, out percent))
                {
                    return true;
                }
            }
        }
        percent = 0;
        return false;
    }

    private bool TryHandlePowerCommand(string cmd, out bool result)
    {
        result = false;
        string? arg = null;

        if (cmd is "питание" or "power")
        {
            arg = string.Empty;
        }
        else
        {
            foreach (string prefix in PowerPrefixes)
            {
                if (cmd.StartsWith(prefix, StringComparison.Ordinal))
                {
                    arg = cmd[prefix.Length..].Trim();
                    break;
                }
            }
        }

        if (arg == null) return false;

        try
        {
            switch (arg)
            {
                case "выключить" or "выключи" or "выключение" or "shutdown" or "off":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerShutdown, "[CMD::POWER]", "SHUTDOWN", 3);
                    ExecutePowerAction(SystemPowerAction.Shutdown, _power.Shutdown);
                    result = true;
                    return true;

                case "перезагрузить" or "перезагрузи" or "перезагрузка" or "ребут" or "restart" or "reboot":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerRestart, "[CMD::POWER]", "RESTART", 3);
                    ExecutePowerAction(SystemPowerAction.Restart, _power.Restart);
                    result = true;
                    return true;

                case "блокировать" or "заблокировать" or "блокировка" or "заблокируй" or "блок" or "lock":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerLock, "[CMD::POWER]", "LOCK", 3);
                    ExecutePowerAction(SystemPowerAction.Lock, () => _power.Lock());
                    result = true;
                    return true;

                default:
                    _sound?.Play(SoundEffect.CmdError);
                    _bubble.Show(CapriPhrases.PowerInvalid, "[CMD::POWER]", "INVALID", 4);
                    result = false;
                    return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PowerFailed, "[CMD::POWER]", "FAILED", 3);
            result = false;
            return true;
        }
    }

    private void ExecutePowerAction(SystemPowerAction action, Action operation)
    {
        if (_executePowerWithAnimation != null)
        {
            _executePowerWithAnimation(action, operation);
        }
        else
        {
            operation();
        }
    }

    public bool TryHandlePendingSelectionInput(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return false;
        }

        string normalized = rawInput.Trim().ToLowerInvariant();
        PendingSelection? pending;
        lock (_selectionLock)
        {
            if (_pendingSelection == null || DateTime.UtcNow > _pendingSelection.ExpiresAtUtc)
            {
                _pendingSelection = null;
                return false;
            }

            if (CancelAliases.Contains(normalized))
            {
                _pendingSelection = null;
                pending = null;
            }
            else
            {
                pending = _pendingSelection;
            }
        }

        if (pending == null)
        {
            _sound?.Play(SoundEffect.UiClick);
            _bubble.Show(CapriPhrases.SelectionCancelled, "[CMD::SELECT]", "CANCELLED", 3);
            return true;
        }

        if (!TryParseSelectionNumber(normalized, out int choice))
        {
            return false;
        }

        int count = pending.IsKill ? pending.KillItems!.Count : pending.LaunchItems!.Count;
        if (choice < 1 || choice > count)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.SelectionInvalidIndex(count), "[CMD::SELECT]", "RETRY", 5);
            return true;
        }

        lock (_selectionLock)
        {
            if (ReferenceEquals(_pendingSelection, pending))
            {
                _pendingSelection = null;
            }
        }
        if (pending.IsKill)
        {
            ExecuteKillSelection(pending.KillItems![choice - 1]);
        }
        else
        {
            ExecuteLaunchSelection(pending.LaunchItems![choice - 1]);
        }

        return true;
    }

    private static bool TryParseSelectionNumber(string normalized, out int number)
    {
        number = 0;
        string cleaned = normalized;
        foreach (string prefix in new[] { "номер ", "вариант ", "пункт ", "выбираю ", "выбери " })
        {
            if (cleaned.StartsWith(prefix, StringComparison.Ordinal))
            {
                cleaned = cleaned[prefix.Length..].Trim();
                break;
            }
        }

        if (int.TryParse(cleaned, out int numeric) && numeric >= 1 && numeric <= 99)
        {
            number = numeric;
            return true;
        }

        return SelectionNumberWords.TryGetValue(cleaned, out number);
    }

    private bool TryHandleLaunchCommand(string trimmed, out bool result)
    {
        result = false;
        string? query = ExtractPrefixArgument(trimmed, LaunchPrefixes);
        if (query == null) return false;

        IReadOnlyList<ProgramCandidate> matches = _programLauncher.SearchTopMatches(query, 5);
        if (matches.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.ProgramNotFound(query), "[CMD::LAUNCH]", "NOT FOUND", 4);
            result = true;
            return true;
        }

        lock (_selectionLock)
        {
            _pendingSelection = new PendingSelection(false, matches, null, DateTime.UtcNow + SelectionTimeout);
        }
        string listText = FormatNumberedList(matches.Select(m => $"{m.DisplayName} [{m.SourceTag}]"));
        _sound?.Play(SoundEffect.UiOpen);
        _bubble.Show(CapriPhrases.ProgramLaunchList(listText), "[CMD::LAUNCH]", "SELECT 1-5", 20);
        result = true;
        return true;
    }

    private bool TryHandleKillCommand(string trimmed, out bool result)
    {
        result = false;
        string? query = ExtractPrefixArgument(trimmed, KillPrefixes);
        if (query == null) return false;

        IReadOnlyList<ProcessCandidate> matches = _processKiller.SearchTopMatches(query, 5);
        if (matches.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.ProcessNotFound(query), "[CMD::KILL]", "NOT FOUND", 4);
            result = true;
            return true;
        }

        lock (_selectionLock)
        {
            _pendingSelection = new PendingSelection(true, null, matches, DateTime.UtcNow + SelectionTimeout);
        }
        string listText = FormatNumberedList(matches.Select(m => m.FormattedLabel));
        _sound?.Play(SoundEffect.UiOpen);
        _bubble.Show(CapriPhrases.ProcessKillList(listText), "[CMD::KILL]", "SELECT 1-5", 20);
        result = true;
        return true;
    }

    private static string? ExtractPrefixArgument(string trimmed, string[] prefixes)
    {
        foreach (string prefix in prefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string arg = trimmed[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(arg))
                {
                    return arg;
                }
            }
        }

        return null;
    }

    private static string FormatNumberedList(IEnumerable<string> items)
    {
        return string.Join("\n", items.Select((item, idx) => $"{idx + 1}. {item}"));
    }

    private void ExecuteLaunchSelection(ProgramCandidate candidate)
    {
        try
        {
            _programLauncher.Launch(candidate);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.ProgramLaunched(candidate.DisplayName), "[CMD::LAUNCH]", "DONE", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.ProgramLaunchFailed(candidate.DisplayName), "[CMD::LAUNCH]", "FAILED", 4);
        }
    }

    private void ExecuteKillSelection(ProcessCandidate candidate)
    {
        try
        {
            int killed = _processKiller.Kill(candidate);
            if (killed > 0)
            {
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.ProcessKilled(candidate.DisplayTitle), "[CMD::KILL]", "DONE", 4);
            }
            else
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(CapriPhrases.ProcessKillFailed(candidate.DisplayTitle), "[CMD::KILL]", "FAILED", 4);
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.ProcessKillFailed(candidate.DisplayTitle), "[CMD::KILL]", "FAILED", 4);
        }
    }
}