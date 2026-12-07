using System.Globalization;
using System.Text;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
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
}
