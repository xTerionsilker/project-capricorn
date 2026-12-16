using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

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

    private static readonly FrozenSet<string> PlannerSelectionVerbTokens =
        FreezeSet("удали", "удалить", "убери", "убрать", "отмени", "отменить", "delete", "remove", "cancel");

    private static readonly FrozenSet<string> OrdinalSuffixTokens =
        FreezeSet("й", "ый", "ой", "ий", "я", "ая", "е", "ое", "ее", "st", "nd", "rd", "th");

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
            PendingSelectionKind.ReminderDelete or PendingSelectionKind.CalendarDelete => pending.PlannerItems!.Count,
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
            case PendingSelectionKind.ReminderDelete:
                ExecuteReminderDeleteSelection(pending.PlannerItems![choice - 1]);
                break;
            case PendingSelectionKind.CalendarDelete:
                ExecuteCalendarDeleteSelection(pending.PlannerItems![choice - 1]);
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
            PendingSelectionKind.ReminderDelete or PendingSelectionKind.CalendarDelete => PlannerSelectionVerbTokens,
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

    private bool TryHandleLaunchPresetCommand(string trimmed, out bool result)
    {
        result = false;
        string? query = ExtractPrefixArgument(trimmed, LaunchPresetPrefixes);
        if (query == null) return false;
        result = true;

        IReadOnlyList<LaunchPreset> presets = _launchPresetsProvider?.Invoke() ?? [];
        var validPresets = presets
            .Where(preset => preset is not null && !string.IsNullOrWhiteSpace(preset.Name))
            .ToList();
        if (validPresets.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.NoLaunchPresets, "[CMD::PRESET]", "EMPTY", 5);
            return true;
        }

        LaunchPreset? preset = FindLaunchPreset(validPresets, query);
        if (preset == null)
        {
            _sound?.Play(SoundEffect.CmdError);
            string available = FormatNumberedList(validPresets.Select(p => p.Name));
            _bubble.Show(CapriPhrases.LaunchPresetNotFound(query, available), "[CMD::PRESET]", "NOT FOUND", 6);
            return true;
        }

        var applications = preset.Applications?
            .Where(app => !string.IsNullOrWhiteSpace(app))
            .Select(app => app.Trim())
            .ToList() ?? [];
        if (applications.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.LaunchPresetEmpty(preset.Name), "[CMD::PRESET]", "EMPTY", 5);
            return true;
        }

        var launched = new List<string>();
        var notFound = new List<string>();
        var failed = new List<string>();
        foreach (string app in applications)
        {
            try
            {
                IReadOnlyList<ProgramCandidate> matches = _programLauncher.SearchTopMatches(app, 1);
                if (matches.Count == 0)
                {
                    notFound.Add(app);
                    continue;
                }

                _programLauncher.Launch(matches[0]);
                launched.Add(matches[0].DisplayName);
            }
            catch
            {
                failed.Add(app);
            }
        }

        if (notFound.Count == 0 && failed.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.LaunchPresetLaunched(preset.Name, FormatNumberedList(launched)), "[CMD::PRESET]", "DONE", 8);
            return true;
        }

        var report = new List<string>();
        if (launched.Count > 0) report.Add($"Запущено: {string.Join(", ", launched)}");
        if (notFound.Count > 0) report.Add($"Не найдено: {string.Join(", ", notFound)}");
        if (failed.Count > 0) report.Add($"Ошибка запуска: {string.Join(", ", failed)}");
        _sound?.Play(launched.Count > 0 ? SoundEffect.UiClick : SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.LaunchPresetPartial(preset.Name, string.Join("\n", report)), "[CMD::PRESET]", launched.Count > 0 ? "PARTIAL" : "FAILED", 8);
        return true;
    }

    private static LaunchPreset? FindLaunchPreset(IReadOnlyList<LaunchPreset> presets, string query)
    {
        string normalizedQuery = NormalizePresetName(query);
        if (normalizedQuery.Length == 0) return null;

        foreach (LaunchPreset preset in presets)
        {
            if (NormalizePresetName(preset.Name) == normalizedQuery) return preset;
        }

        var containsMatches = presets
            .Where(preset =>
            {
                string normalizedName = NormalizePresetName(preset.Name);
                return normalizedName.Contains(normalizedQuery, StringComparison.Ordinal) ||
                    normalizedQuery.Contains(normalizedName, StringComparison.Ordinal);
            })
            .ToList();
        if (containsMatches.Count == 1) return containsMatches[0];
        if (containsMatches.Count > 1) return null;

        IReadOnlyList<string> queryVariants = RussianPhoneticTranscriber.Transcribe(query);
        if (queryVariants.Count == 0) return null;

        var phoneticMatches = presets
            .Where(preset => RussianPhoneticTranscriber.Transcribe(preset.Name)
                .Any(variant => queryVariants.Contains(variant, StringComparer.Ordinal)))
            .ToList();
        return phoneticMatches.Count == 1 ? phoneticMatches[0] : null;
    }

    private static string NormalizePresetName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var builder = new StringBuilder(name.Length);
        foreach (char c in name.Trim().ToLowerInvariant())
        {
            char normalized = c == 'ё' ? 'е' : c;
            if (char.IsLetterOrDigit(normalized)) builder.Append(normalized);
        }
        return builder.ToString();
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
}
