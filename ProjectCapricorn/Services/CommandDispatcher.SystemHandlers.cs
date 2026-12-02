using System.Globalization;
using System.Text;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly string[] SelectionPrefixes =
        ["номер ", "вариант ", "пункт ", "выбираю ", "выбери "];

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

        if (!TryParseSelectionNumber(normalized, out int choice)) return false;

        int count = pending.IsKill ? pending.KillItems!.Count : pending.LaunchItems!.Count;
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

        if (pending.IsKill) ExecuteKillSelection(pending.KillItems![choice - 1]);
        else ExecuteLaunchSelection(pending.LaunchItems![choice - 1]);
        return true;
    }

    private static bool TryParseSelectionNumber(string normalized, out int number)
    {
        number = 0;
        string cleaned = normalized;
        foreach (string prefix in SelectionPrefixes)
        {
            if (cleaned.StartsWith(prefix, StringComparison.Ordinal))
            {
                cleaned = cleaned[prefix.Length..].Trim();
                break;
            }
        }

        if (int.TryParse(cleaned, out int numeric) && numeric is >= 1 and <= 99)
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
}
