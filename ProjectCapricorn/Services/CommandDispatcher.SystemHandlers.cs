using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly FrozenSet<string> SelectionFillerTokens =
        FreezeSet("ну", "эй", "ок", "окей", "давай", "пожалуйста", "please");

    private static readonly FrozenSet<string> SelectionPrefixTokens =
        FreezeSet("номер", "вариант", "пункт", "выбираю", "выбери", "цифра", "строка", "элемент", "number", "option", "item", "choice", "select", "choose", "pick");

    private static readonly FrozenSet<string> SelectionSuffixTokens =
        FreezeSet("вариант", "пункт", "номер", "программа", "программу", "процесс", "строка", "строку", "элемент", "пожалуйста", "option", "item", "choice", "please");

    private static readonly FrozenSet<string> LaunchSelectionVerbTokens =
        FreezeSet("запусти", "запустить", "открой", "открыть", "включи", "включить", "старт", "launch", "start", "open", "run");

    private static readonly FrozenSet<string> KillSelectionVerbTokens =
        FreezeSet("убей", "убить", "закрой", "закрыть", "заверши", "завершить", "выруби", "прибей", "kill", "close", "terminate");

    private static readonly FrozenSet<string> YouTubeSelectionVerbTokens =
        FreezeSet("открой", "открыть", "включи", "включить", "запусти", "запустить", "посмотри", "посмотреть", "смотри", "смотреть", "open", "play", "watch");

    private static readonly FrozenSet<string> OrdinalSuffixTokens =
        FreezeSet("й", "ый", "ой", "ий", "я", "ая", "е", "ое", "ее", "st", "nd", "rd", "th");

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

            var sb = new StringBuilder();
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
            _bubble.Show(CapriPhrases.TempCleanupDone(result.DeletedFiles, freed), "[CMD::CLEANUP]", "DONE", 5);

            var sb = new StringBuilder();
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

        if (BrowserCleanAllExactAliases.Contains(cmd)) targets = BrowserCleanupTargets.All;
        else if (BrowserCacheExactAliases.Contains(cmd)) targets = BrowserCleanupTargets.Cache;
        else if (BrowserHistoryExactAliases.Contains(cmd)) targets = BrowserCleanupTargets.History;
        else if (BrowserAutofillExactAliases.Contains(cmd)) targets = BrowserCleanupTargets.Autofill;
        else
        {
            foreach (string prefix in BrowserPrefixes)
            {
                if (cmd.StartsWith(prefix, StringComparison.Ordinal))
                {
                    matchedPrefix = true;
                    targets = ParseBrowserCleanupTargets(cmd[prefix.Length..].Trim());
                    break;
                }
            }
        }

        if (!matchedPrefix && targets == BrowserCleanupTargets.None) return false;
        if (targets == BrowserCleanupTargets.None)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.BrowserCleanInvalid, "[CMD::BROWSER]", "INVALID", 4);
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
        if (string.IsNullOrWhiteSpace(arg)) return BrowserCleanupTargets.None;

        string normalized = arg.Trim().ToLowerInvariant();
        BrowserCleanupTargets targets = BrowserCleanupTargets.None;

        if (normalized.Contains("кэш", StringComparison.Ordinal)
            || normalized.Contains("кеш", StringComparison.Ordinal)
            || normalized.Contains("cache", StringComparison.Ordinal))
            targets |= BrowserCleanupTargets.Cache;

        if (normalized.Contains("истори", StringComparison.Ordinal)
            || normalized.Contains("history", StringComparison.Ordinal))
            targets |= BrowserCleanupTargets.History;

        if (normalized.Contains("данн", StringComparison.Ordinal)
            || normalized.Contains("автозаполнен", StringComparison.Ordinal)
            || normalized.Contains("autofill", StringComparison.Ordinal)
            || normalized.Contains("data", StringComparison.Ordinal))
            targets |= BrowserCleanupTargets.Autofill;

        if (targets == BrowserCleanupTargets.None
            && (normalized is "всё" or "все" or "all" or "полностью" or "очисти" or "очистить" or "очистка" or "clean" or "clear"))
            targets = BrowserCleanupTargets.All;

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
            _bubble.Show(CapriPhrases.BrowserCleanDone(result.FoundBrowsers.Count, result.DeletedFiles, freed), "[CMD::BROWSER]", "DONE", 5);

            var sb = new StringBuilder();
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
                result = NotifyVolumeSuccess(CapriPhrases.VolumeMuted, "MUTED");
                return true;
            }
            if (UnmuteAliases.Contains(cmd))
            {
                _volume.SetMute(false);
                result = NotifyVolumeSuccess(CapriPhrases.VolumeUnmuted(_volume.GetVolumePercent()), "UNMUTED");
                return true;
            }
            if (VolumeUpExactAliases.Contains(cmd))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeLevel(_volume.ChangeVolume(DefaultVolumeStep)), "UP");
                return true;
            }
            if (VolumeDownExactAliases.Contains(cmd))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeLevel(_volume.ChangeVolume(-DefaultVolumeStep)), "DOWN");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeUpPrefixes, out int upDelta))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeIncreased(_volume.ChangeVolume(upDelta)), "UP");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeDownPrefixes, out int downDelta))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeDecreased(_volume.ChangeVolume(-downDelta)), "DOWN");
                return true;
            }
            if (TryMatchVolumePercentPrefix(cmd, VolumeSetPrefixes, out int target))
            {
                result = NotifyVolumeSuccess(CapriPhrases.VolumeSet(_volume.SetVolume(target)), "SET");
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

    private bool NotifyVolumeSuccess(string phrase, string statusTag)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(phrase, "[CMD::VOLUME]", statusTag, 3);
        return true;
    }

    private static bool TryMatchVolumePercentPrefix(string cmd, string[] prefixes, out int percent)
    {
        string? arg = ExtractPrefixArgument(cmd, prefixes, StringComparison.Ordinal);
        if (arg != null && SystemVolumeService.TryParsePercent(arg, out percent)) return true;
        percent = 0;
        return false;
    }

    private bool TryHandlePowerCommand(string cmd, out bool result)
    {
        result = false;
        string? arg = cmd is "питание" or "power"
            ? string.Empty
            : ExtractPrefixArgument(cmd, PowerPrefixes, StringComparison.Ordinal, allowEmpty: true);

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
                    return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PowerFailed, "[CMD::POWER]", "FAILED", 3);
            return true;
        }
    }

    private void ExecutePowerAction(SystemPowerAction action, Action operation)
    {
        if (_executePowerWithAnimation != null) _executePowerWithAnimation(action, operation);
        else operation();
    }

    public bool TryHandlePendingSelectionInput(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput)) return false;

        string[] tokens = TokenizeSelectionInput(rawInput);
        if (tokens.Length == 0) return false;

        bool isCancel = IsSelectionCancelled(tokens);
        PendingSelection? pending;
        lock (_selectionLock)
        {
            if (_pendingSelection == null || DateTime.UtcNow > _pendingSelection.ExpiresAtUtc)
            {
                _pendingSelection = null;
                return false;
            }

            if (isCancel)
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

        if (!TryParseSelectionNumber(tokens, pending.Kind, out int choice)) return false;

        int count = pending.Kind switch
        {
            PendingSelectionKind.Kill => pending.KillItems!.Count,
            PendingSelectionKind.YouTube => pending.YouTubeItems!.Count,
            _ => pending.LaunchItems!.Count
        };
        if (choice < 1 || choice > count)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.SelectionInvalidIndex(count), "[CMD::SELECT]", "RETRY", 5);
            return true;
        }

        lock (_selectionLock)
        {
            if (ReferenceEquals(_pendingSelection, pending)) _pendingSelection = null;
        }

        switch (pending.Kind)
        {
            case PendingSelectionKind.Kill:
                ExecuteKillSelection(pending.KillItems![choice - 1]);
                break;
            case PendingSelectionKind.YouTube:
                ExecuteYouTubeSelection(pending.YouTubeItems![choice - 1]);
                break;
            default:
                ExecuteLaunchSelection(pending.LaunchItems![choice - 1]);
                break;
        }
        return true;
    }

    private static string[] TokenizeSelectionInput(string rawInput)
    {
        string lower = rawInput.Trim().ToLowerInvariant();
        Span<char> buffer = lower.Length <= 256 ? stackalloc char[lower.Length] : new char[lower.Length];
        for (int i = 0; i < lower.Length; i++)
        {
            char c = lower[i];
            buffer[i] = char.IsLetterOrDigit(c) ? c : ' ';
        }
        return new string(buffer).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool IsSelectionCancelled(string[] tokens)
    {
        if (CancelAliases.Contains(string.Join(' ', tokens))) return true;

        int start = 0;
        int end = tokens.Length;
        while (start < end && SelectionFillerTokens.Contains(tokens[start])) start++;
        while (end > start && SelectionFillerTokens.Contains(tokens[end - 1])) end--;
        return start < end && CancelAliases.Contains(string.Join(' ', tokens, start, end - start));
    }

    private static bool TryParseSelectionNumber(string[] tokens, PendingSelectionKind kind, out int number)
    {
        number = 0;
        int start = 0;
        int end = tokens.Length;
        bool usedActionPrefix = false;
        FrozenSet<string> actionVerbs = kind switch
        {
            PendingSelectionKind.Kill => KillSelectionVerbTokens,
            PendingSelectionKind.YouTube => YouTubeSelectionVerbTokens,
            _ => LaunchSelectionVerbTokens
        };

        while (start < end)
        {
            if (start + 1 < end &&
                ((tokens[start] == "под" && tokens[start + 1] == "номером") ||
                 (tokens[start] == "пусть" && tokens[start + 1] == "будет")))
            {
                start += 2;
                continue;
            }
            if (SelectionFillerTokens.Contains(tokens[start]) || SelectionPrefixTokens.Contains(tokens[start]))
            {
                start++;
                continue;
            }
            if (!usedActionPrefix && actionVerbs.Contains(tokens[start]))
            {
                usedActionPrefix = true;
                start++;
                continue;
            }
            break;
        }

        while (end > start && SelectionSuffixTokens.Contains(tokens[end - 1])) end--;

        int remaining = end - start;
        if (remaining == 2 &&
            int.TryParse(tokens[start], NumberStyles.None, CultureInfo.InvariantCulture, out _) &&
            OrdinalSuffixTokens.Contains(tokens[start + 1]))
        {
            remaining = 1;
        }
        if (remaining != 1) return false;

        return TryParseSelectionToken(tokens[start], usedActionPrefix, out number);
    }

    private static bool TryParseSelectionToken(string token, bool usedActionPrefix, out int number)
    {
        if (int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int numeric) && numeric is >= 1 and <= 99)
        {
            if (usedActionPrefix && numeric > 5) { number = 0; return false; }
            number = numeric;
            return true;
        }

        int split = 0;
        while (split < token.Length && char.IsAsciiDigit(token[split])) split++;
        if (split > 0 && split < token.Length &&
            OrdinalSuffixTokens.Contains(token[split..]) &&
            int.TryParse(token[..split], NumberStyles.None, CultureInfo.InvariantCulture, out int ordNumeric) &&
            ordNumeric is >= 1 and <= 99)
        {
            if (usedActionPrefix && ordNumeric > 5) { number = 0; return false; }
            number = ordNumeric;
            return true;
        }

        return SelectionNumberWords.TryGetValue(token, out number);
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
            _pendingSelection = new PendingSelection(PendingSelectionKind.Launch, matches, null, null, DateTime.UtcNow + SelectionTimeout);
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
            _pendingSelection = new PendingSelection(PendingSelectionKind.Kill, null, matches, null, DateTime.UtcNow + SelectionTimeout);
        }
        string listText = FormatNumberedList(matches.Select(m => m.FormattedLabel));
        _sound?.Play(SoundEffect.UiOpen);
        _bubble.Show(CapriPhrases.ProcessKillList(listText), "[CMD::KILL]", "SELECT 1-5", 20);
        result = true;
        return true;
    }

    private static string? ExtractPrefixArgument(
        string text,
        string[] prefixes,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase,
        bool allowEmpty = false)
    {
        foreach (string prefix in prefixes)
        {
            if (text.StartsWith(prefix, comparison))
            {
                string arg = text[prefix.Length..].Trim();
                if (allowEmpty || !string.IsNullOrEmpty(arg)) return arg;
            }
        }
        return null;
    }

    private static string FormatNumberedList(IEnumerable<string> items) =>
        string.Join("\n", items.Select((item, idx) => $"{idx + 1}. {item}"));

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

    private bool TryHandleYouTubeCommand(string trimmed, string cmd, out bool result)
    {
        result = false;
        if (YouTubeHomeAliases.Contains(cmd))
        {
            result = OpenYouTubePage(YouTubeService.HomeUrl, CapriPhrases.YouTubeHome, "HOME");
            return true;
        }

        if (YouTubeHistoryAliases.Contains(cmd))
        {
            result = OpenYouTubePage(YouTubeService.HistoryUrl, CapriPhrases.YouTubeHistory, "HISTORY");
            return true;
        }

        string? query = ExtractPrefixArgument(trimmed, YouTubeSearchPrefixes);
        if (query == null) return false;

        _sound?.Play(SoundEffect.UiTick);
        _bubble.Show(CapriPhrases.YouTubeSearching(query), "[CMD::YOUTUBE]", "SEARCHING", 5);
        _ = RunYouTubeSearchAsync(query);
        result = true;
        return true;
    }

    private bool OpenYouTubePage(string url, string phrase, string statusTag)
    {
        try
        {
            _urlOpener.Open(url);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(phrase, "[CMD::YOUTUBE]", statusTag, 4);
            return true;
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeOpenFailed, "[CMD::YOUTUBE]", "FAILED", 4);
            return false;
        }
    }

    private async Task RunYouTubeSearchAsync(string query)
    {
        try
        {
            IReadOnlyList<YouTubeVideoCandidate> matches = await _youTube.SearchTopVideosAsync(query, 5);
            if (matches.Count == 0)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(CapriPhrases.YouTubeNotFound(query), "[CMD::YOUTUBE]", "NOT FOUND", 4);
                return;
            }

            lock (_selectionLock)
            {
                _pendingSelection = new PendingSelection(
                    PendingSelectionKind.YouTube,
                    null,
                    null,
                    matches,
                    DateTime.UtcNow + SelectionTimeout);
            }

            string listText = FormatNumberedList(matches.Select(FormatYouTubeCandidateLine));
            _sound?.Play(SoundEffect.UiOpen);
            _bubble.Show(CapriPhrases.YouTubeSearchList(listText), "[CMD::YOUTUBE]", "SELECT 1-5", 20);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeSearchFailed(query), "[CMD::YOUTUBE]", "FAILED", 4);
        }
    }

    internal static string FormatYouTubeCandidateLine(YouTubeVideoCandidate candidate)
    {
        const int maxTitleLength = 42;
        string title = candidate.Title.Length > maxTitleLength
            ? string.Concat(candidate.Title.AsSpan(0, maxTitleLength - 1), "…")
            : candidate.Title;

        return string.IsNullOrWhiteSpace(candidate.DurationText)
            ? title
            : $"{title} [{candidate.DurationText}]";
    }

    private void ExecuteYouTubeSelection(YouTubeVideoCandidate candidate)
    {
        try
        {
            _urlOpener.Open(candidate.Url);
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.YouTubeOpeningVideo(candidate.Title), "[CMD::YOUTUBE]", "PLAY", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.YouTubeOpenFailed, "[CMD::YOUTUBE]", "FAILED", 4);
        }
    }
}
