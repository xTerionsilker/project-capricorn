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
}
