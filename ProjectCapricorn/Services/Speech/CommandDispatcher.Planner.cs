using System.Collections.Frozen;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly FrozenSet<string> PlannerAlertAckAliases =
        FreezeSet("готово", "выполнено", "исполнено", "сделано", "понятно", "поняла", "done");

    private static readonly FrozenSet<string> PlannerAlertSnoozeAliases =
        FreezeSet("отложи", "отложи напоминание", "отложи событие");

    private static readonly string[] PlannerAlertSnoozePrefixes =
        ["отложи напоминание на", "отложи событие на", "отложи на", "snooze for", "snooze"];

    private static readonly FrozenSet<string> OpenPlannerAliases =
        FreezeSet("открой календарь", "открой напоминания", "открой план", "открой мой план",
            "открой планировщик", "календарь", "мой календарь", "планировщик", "open calendar", "open planner");

    private static readonly FrozenSet<string> ReminderListAliases =
        FreezeSet("напоминания", "мои напоминания", "покажи напоминания", "покажи мои напоминания",
            "список напоминаний", "какие у меня напоминания", "reminders", "my reminders");

    private static readonly FrozenSet<string> CalendarTodayAliases =
        FreezeSet("что у меня сегодня", "что сегодня", "что у меня", "события на сегодня",
            "какие события сегодня", "покажи календарь на сегодня", "calendar today");

    private static readonly FrozenSet<string> CalendarTomorrowAliases =
        FreezeSet("что у меня завтра", "что завтра", "события на завтра", "какие события завтра",
            "покажи календарь на завтра", "calendar tomorrow");

    private static readonly FrozenSet<string> CalendarWeekAliases =
        FreezeSet("что у меня на неделе", "что на этой неделе", "события на неделю", "ближайшие события",
            "что у меня впереди", "календарь на неделю");

    private static readonly string[] ReminderCreatePrefixes =
        ["создай напоминание", "добавь напоминание", "новое напоминание", "напомни мне", "напомни", "remind me", "remind"];

    private static readonly string[] CalendarCreatePrefixes =
        ["создай событие", "добавь событие", "новое событие", "создай встречу", "добавь встречу",
            "добавь в календарь", "запиши в календарь", "событие в календаре", "calendar event", "add event", "add meeting"];

    private static readonly string[] ReminderDeletePrefixes =
        ["удали напоминание", "удалить напоминание", "убери напоминание", "отмени напоминание", "delete reminder", "remove reminder"];

    private static readonly string[] CalendarDeletePrefixes =
        ["удали событие", "удалить событие", "убери событие", "отмени событие",
            "удали встречу", "убери встречу", "отмени встречу", "delete event", "remove event"];

    private static readonly string[] ReminderReschedulePrefixes =
        ["перенеси напоминание", "перенести напоминание", "измени напоминание", "изменить напоминание",
            "reschedule reminder", "move reminder"];

    private static readonly string[] ReminderCompletePrefixes =
        ["выполни напоминание", "выполнить напоминание", "заверши напоминание", "завершить напоминание",
            "закрой напоминание", "complete reminder"];

    private const int PlannerSelectionLimit = 9;
    private const int DefaultCalendarRemindBeforeMinutes = 15;

    private bool TryHandlePlannerCommand(string trimmed, string cmd, out bool result)
    {
        result = false;

        if (TryHandlePlannerAlertResponse(cmd, out result)) return true;

        if (OpenPlannerAliases.Contains(cmd) && _openPlanner is not null)
        {
            _openPlanner();
            result = true;
            return true;
        }

        if (_reminders is not null && ReminderListAliases.Contains(cmd))
        {
            result = HandleReminderListCommand();
            return true;
        }

        if (_calendar is not null && (CalendarTodayAliases.Contains(cmd)
            || CalendarTomorrowAliases.Contains(cmd) || CalendarWeekAliases.Contains(cmd)))
        {
            result = HandleCalendarQueryCommand(cmd);
            return true;
        }

        if (_reminders is not null)
        {
            string? deleteRest = ExtractPrefixArgument(trimmed, ReminderDeletePrefixes, allowEmpty: true);
            if (deleteRest is not null)
            {
                result = HandleReminderDeleteCommand(deleteRest);
                return true;
            }

            string? rescheduleRest = ExtractPrefixArgument(trimmed, ReminderReschedulePrefixes, allowEmpty: true);
            if (rescheduleRest is not null)
            {
                result = HandleReminderRescheduleCommand(rescheduleRest);
                return true;
            }

            string? completeRest = ExtractPrefixArgument(trimmed, ReminderCompletePrefixes, allowEmpty: true);
            if (completeRest is not null)
            {
                result = HandleReminderCompleteCommand(completeRest);
                return true;
            }
        }

        if (_calendar is not null)
        {
            string? deleteEventRest = ExtractPrefixArgument(trimmed, CalendarDeletePrefixes, allowEmpty: true);
            if (deleteEventRest is not null)
            {
                result = HandleCalendarDeleteCommand(deleteEventRest);
                return true;
            }
        }

        if (_reminders is not null)
        {
            string? createRest = ExtractPrefixArgument(trimmed, ReminderCreatePrefixes, allowEmpty: true);
            if (createRest is not null)
            {
                result = HandleReminderCreateCommand(createRest);
                return true;
            }
        }

        if (_calendar is not null)
        {
            string? createEventRest = ExtractPrefixArgument(trimmed, CalendarCreatePrefixes, allowEmpty: true);
            if (createEventRest is not null)
            {
                result = HandleCalendarCreateCommand(createEventRest);
                return true;
            }
        }

        return false;
    }

    private bool TryHandlePlannerAlertResponse(string cmd, out bool result)
    {
        result = false;
        if (_plannerAlertHandler is null) return false;

        if (PlannerAlertAckAliases.Contains(cmd))
        {
            result = _plannerAlertHandler(PlannerAlertResponse.Acknowledge, TimeSpan.Zero);
            return result;
        }

        if (PlannerAlertSnoozeAliases.Contains(cmd))
        {
            result = _plannerAlertHandler(PlannerAlertResponse.Snooze, TimeSpan.FromMinutes(10));
            return result;
        }

        string? snoozeRest = ExtractPrefixArgument(cmd, PlannerAlertSnoozePrefixes, allowEmpty: true);
        if (snoozeRest is not null)
        {
            TimeSpan delay = PlannerTimeParser.TryParseDurationText(snoozeRest, out TimeSpan parsed)
                ? parsed
                : TimeSpan.FromMinutes(10);
            result = _plannerAlertHandler(PlannerAlertResponse.Snooze, delay);
            return result;
        }

        return false;
    }

    private bool HandleReminderCreateCommand(string rest)
    {
        DateTime now = _plannerClock();
        if (!PlannerTimeParser.TryExtractSchedule(rest, now, out DateTime dueAt, out string title))
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNoTime, "[PLAN//ERROR]", "NO TIME", 5);
            return true;
        }

        title = title.Trim();
        if (title.Length == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerEmptyTitle, "[PLAN//ERROR]", "NO TITLE", 5);
            return true;
        }

        while (dueAt <= now) dueAt = dueAt.AddDays(1);

        ReminderItem item = _reminders!.Add(title, dueAt);
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.ReminderCreated(item.Title, PlannerTextFormatter.FormatWhen(item.DueAt, now)),
            "[PLAN//REMIND]", "SET", 5);
        return true;
    }

    private bool HandleReminderListCommand()
    {
        IReadOnlyList<ReminderItem> upcoming = _reminders!.GetAll();
        if (upcoming.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//REMIND]", "EMPTY", 4);
            return true;
        }

        DateTime now = _plannerClock();
        string listText = FormatNumberedList(upcoming.Select(item =>
            $"{PlannerTextFormatter.FormatWhen(item.EffectiveDueAt, now)} — {item.Title}"));
        _onDetailedOutput?.Invoke($"[REMINDERS]\n{listText}");

        ReminderItem nearest = upcoming[0];
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(
            $"{upcoming.Count} напоминаний. Ближайшее: «{nearest.Title}» ({PlannerTextFormatter.FormatWhen(nearest.EffectiveDueAt, now)})",
            "[PLAN//REMIND]", "LIST", 6);
        return true;
    }

    private bool HandleReminderDeleteCommand(string rest)
    {
        IReadOnlyList<ReminderItem> upcoming = _reminders!.GetAll();
        if (upcoming.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//REMIND]", "EMPTY", 4);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(rest))
        {
            int targetIndex = ResolvePlannerIndex(upcoming.Select(item => item.Title).ToList(), rest, out int indexErrorCount);
            if (targetIndex < 0)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(indexErrorCount > 0
                        ? CapriPhrases.SelectionInvalidIndex(indexErrorCount)
                        : $"Не нашла напоминание «{rest.Trim()}»",
                    "[PLAN//ERROR]", "NOT FOUND", 5);
                return true;
            }

            return DeleteReminderByVoice(upcoming[targetIndex]);
        }

        IReadOnlyList<ReminderItem> snapshot = upcoming.Take(PlannerSelectionLimit).ToList();
        DateTime now = _plannerClock();
        var items = snapshot.Select(item => new PlannerSelectionItem(
            item.Id,
            item.Title,
            $"{PlannerTextFormatter.FormatWhen(item.EffectiveDueAt, now)} — {item.Title}")).ToList();
        lock (_selectionLock)
        {
            _pendingSelection = new PendingSelection(
                PendingSelectionKind.ReminderDelete, null, null, null,
                DateTime.UtcNow + SelectionTimeout, items);
        }

        _sound?.Play(SoundEffect.UiOpen);
        _bubble.Show($"Что удалить? Скажи номер:\n{FormatNumberedList(items.Select(item => item.Label))}",
            "[PLAN//DELETE]", "SELECT", 20);
        return true;
    }

    private bool DeleteReminderByVoice(ReminderItem target)
    {
        if (_reminders!.Delete(target.Id))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.ReminderDeleted(target.Title), "[PLAN//REMIND]", "DELETED", 4);
            return true;
        }

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//ERROR]", "FAILED", 4);
        return true;
    }

    private bool HandleReminderCompleteCommand(string rest)
    {
        IReadOnlyList<ReminderItem> upcoming = _reminders!.GetAll();
        if (upcoming.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//REMIND]", "EMPTY", 4);
            return true;
        }

        int targetIndex = ResolvePlannerIndex(upcoming.Select(item => item.Title).ToList(), rest, out int indexErrorCount);
        if (targetIndex < 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(indexErrorCount > 0
                    ? CapriPhrases.SelectionInvalidIndex(indexErrorCount)
                    : $"Не нашла напоминание «{rest.Trim()}»",
                "[PLAN//ERROR]", "NOT FOUND", 5);
            return true;
        }

        ReminderItem target = upcoming[targetIndex];
        _reminders.Complete(target.Id);
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.ReminderCompleted(target.Title), "[PLAN//REMIND]", "DONE", 4);
        return true;
    }

    private bool HandleReminderRescheduleCommand(string rest)
    {
        IReadOnlyList<ReminderItem> upcoming = _reminders!.GetAll();
        if (upcoming.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//REMIND]", "EMPTY", 4);
            return true;
        }

        string[] tokens = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int selectedIndex = 1;
        string scheduleText = rest.Trim();

        if (tokens.Length > 1)
        {
            string[] lowerTokens = tokens.Select(token => token.ToLowerInvariant()).ToArray();
            if (PlannerTimeParser.TryParseNumberAt(lowerTokens, 0, out int parsedIndex, out int numberLength)
                && parsedIndex >= 1)
            {
                int nextIndex = numberLength;
                bool looksLikeSchedule = nextIndex >= tokens.Length
                    || lowerTokens[nextIndex] is "на" or "через" or "сегодня" or "завтра" or "послезавтра" or "в";
                if (looksLikeSchedule)
                {
                    selectedIndex = parsedIndex;
                    scheduleText = string.Join(' ', tokens.Skip(numberLength)).Trim();
                }
            }
        }

        if (scheduleText.StartsWith("на ", StringComparison.OrdinalIgnoreCase))
        {
            string stripped = scheduleText[3..].Trim();
            if (PlannerTimeParser.TryExtractSchedule(stripped, _plannerClock(), out _, out _))
            {
                scheduleText = stripped;
            }
        }

        if (selectedIndex < 1 || selectedIndex > upcoming.Count)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.SelectionInvalidIndex(upcoming.Count), "[PLAN//ERROR]", "RETRY", 5);
            return true;
        }

        DateTime now = _plannerClock();
        if (!PlannerTimeParser.TryExtractSchedule(scheduleText, now, out DateTime dueAt, out string remainingTitle))
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNoTime, "[PLAN//ERROR]", "NO TIME", 5);
            return true;
        }

        while (dueAt <= now) dueAt = dueAt.AddDays(1);

        ReminderItem target = upcoming[selectedIndex - 1];
        string newTitle = string.IsNullOrWhiteSpace(remainingTitle) ? target.Title : remainingTitle.Trim();
        _reminders.Update(target.Id, newTitle, dueAt);
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.ReminderRescheduled(newTitle, PlannerTextFormatter.FormatWhen(dueAt, now)),
            "[PLAN//REMIND]", "MOVED", 5);
        return true;
    }

    private bool HandleCalendarCreateCommand(string rest)
    {
        DateTime now = _plannerClock();
        _ = PlannerTimeParser.TryExtractRecurrence(rest, out string afterRecurrence, out CalendarRecurrence recurrence);
        string recurrenceSource = string.IsNullOrWhiteSpace(rest) ? rest : afterRecurrence;
        _ = PlannerTimeParser.TryExtractDuration(recurrenceSource, out string afterDuration, out TimeSpan? duration);
        string scheduleSource = duration is null ? recurrenceSource : afterDuration;

        if (!PlannerTimeParser.TryExtractSchedule(scheduleSource, now, out DateTime startAt, out string title) ||
            string.IsNullOrWhiteSpace(title))
        {
            bool scheduleParsed = PlannerTimeParser.TryExtractSchedule(scheduleSource, now, out _, out _);
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(scheduleParsed ? CapriPhrases.PlannerEmptyTitle : CapriPhrases.PlannerNoTime,
                "[PLAN//ERROR]", scheduleParsed ? "NO TITLE" : "NO TIME", 5);
            return true;
        }

        DateTime? endAt = duration is { } span && span > TimeSpan.Zero ? startAt.Add(span) : null;
        CalendarEvent item = _calendar!.Add(title.Trim(), null, startAt, endAt, recurrence, DefaultCalendarRemindBeforeMinutes);
        string whenText = PlannerTextFormatter.FormatWhen(item.StartAt, now);
        if (recurrence != CalendarRecurrence.None)
        {
            whenText += $" · {CalendarRecurrenceInfo.GetLabel(recurrence).ToLowerInvariant()}";
        }

        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(CapriPhrases.CalendarCreated(item.Title, whenText), "[PLAN//CALENDAR]", "SET", 5);
        return true;
    }

    private bool HandleCalendarQueryCommand(string cmd)
    {
        DateTime now = _plannerClock();
        DateTime from;
        DateTime to;
        string headerStatus;
        if (CalendarTomorrowAliases.Contains(cmd))
        {
            DateTime day = now.Date.AddDays(1);
            from = day;
            to = day.AddDays(1).AddTicks(-1);
            headerStatus = "TOMORROW";
        }
        else if (CalendarWeekAliases.Contains(cmd))
        {
            from = now;
            to = now.Date.AddDays(7).AddDays(1).AddTicks(-1);
            headerStatus = "WEEK";
        }
        else
        {
            from = now.Date;
            to = now.Date.AddDays(1).AddTicks(-1);
            headerStatus = "TODAY";
        }

        IReadOnlyList<CalendarOccurrence> occurrences = _calendar!.GetOccurrences(from, to);
        if (CalendarWeekAliases.Contains(cmd))
        {
            occurrences = occurrences.Take(10).ToList();
        }

        if (occurrences.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//CALENDAR]", "EMPTY", 4);
            return true;
        }

        string listText = FormatNumberedList(occurrences.Select(occurrence =>
            PlannerTextFormatter.FormatOccurrenceLabel(occurrence, now)));
        _onDetailedOutput?.Invoke($"[CALENDAR]\n{listText}");

        CalendarOccurrence first = occurrences[0];
        _sound?.Play(SoundEffect.CmdOk);
        _bubble.Show(
            $"{occurrences.Count} событий. Ближайшее: «{first.Event.Title}» ({PlannerTextFormatter.FormatWhen(first.OccurrenceStart, now)})",
            "[PLAN//CALENDAR]", headerStatus, 6);
        return true;
    }

    private bool HandleCalendarDeleteCommand(string rest)
    {
        DateTime now = _plannerClock();
        IReadOnlyList<(CalendarEvent Event, DateTime NextStart)> upcoming = GetUpcomingCalendarEvents(now);
        if (upcoming.Count == 0)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//CALENDAR]", "EMPTY", 4);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(rest))
        {
            var target = ResolvePlannerEventSelection(upcoming, rest, out int indexErrorCount);
            if (target is null)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(indexErrorCount > 0
                        ? CapriPhrases.SelectionInvalidIndex(indexErrorCount)
                        : $"Не нашла событие «{rest.Trim()}»",
                    "[PLAN//ERROR]", "NOT FOUND", 5);
                return true;
            }

            return DeleteCalendarEventByVoice(target.Value.Event);
        }

        IReadOnlyList<(CalendarEvent Event, DateTime NextStart)> snapshot = upcoming.Take(PlannerSelectionLimit).ToList();
        var items = snapshot.Select(entry => new PlannerSelectionItem(
            entry.Event.Id,
            entry.Event.Title,
            FormatCalendarSelectionLabel(entry.Event, entry.NextStart, now))).ToList();
        lock (_selectionLock)
        {
            _pendingSelection = new PendingSelection(
                PendingSelectionKind.CalendarDelete, null, null, null,
                DateTime.UtcNow + SelectionTimeout, items);
        }

        _sound?.Play(SoundEffect.UiOpen);
        _bubble.Show($"Какое событие удалить? Скажи номер:\n{FormatNumberedList(items.Select(item => item.Label))}",
            "[PLAN//DELETE]", "SELECT", 20);
        return true;
    }

    private bool DeleteCalendarEventByVoice(CalendarEvent target)
    {
        if (_calendar!.Delete(target.Id))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.CalendarDeleted(target.Title), "[PLAN//CALENDAR]", "DELETED", 4);
            return true;
        }

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.PlannerNone, "[PLAN//ERROR]", "FAILED", 4);
        return true;
    }

    private List<(CalendarEvent Event, DateTime NextStart)> GetUpcomingCalendarEvents(DateTime now)
    {
        DateTime from = now.Date;
        var result = new List<(CalendarEvent Event, DateTime NextStart)>();
        foreach (CalendarEvent item in _calendar!.GetAll())
        {
            DateTime? next = _calendar.GetNextOccurrenceStart(item.Id, from);
            if (next is { } nextStart) result.Add((item, nextStart));
        }

        return result
            .OrderBy(entry => entry.NextStart)
            .ThenBy(entry => entry.Event.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static (CalendarEvent Event, DateTime NextStart)? ResolvePlannerEventSelection(
        IReadOnlyList<(CalendarEvent Event, DateTime NextStart)> upcoming, string rest, out int indexErrorCount)
    {
        indexErrorCount = 0;
        int resolvedIndex = ResolvePlannerIndex(
            upcoming.Select(entry => entry.Event.Title).ToList(), rest, out indexErrorCount);
        return resolvedIndex < 0 ? null : upcoming[resolvedIndex];
    }

    private static int ResolvePlannerIndex(IReadOnlyList<string> titles, string rest, out int indexErrorCount)
    {
        indexErrorCount = 0;
        string[] tokens = rest.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int index = 0;
        int numberLength = 0;
        bool parsedNumber = tokens.Length > 0
            && PlannerTimeParser.TryParseNumberAt(tokens, 0, out index, out numberLength);
        bool looksLikeIndex = parsedNumber
            && (tokens.Length == numberLength
                || (tokens.Length == numberLength + 1 && SelectionSuffixTokens.Contains(tokens[numberLength])));
        if (looksLikeIndex)
        {
            if (index < 1 || index > titles.Count)
            {
                indexErrorCount = titles.Count;
                return -1;
            }

            return index - 1;
        }

        string query = rest.Trim();
        for (int i = 0; i < titles.Count; i++)
        {
            if (titles[i].Contains(query, StringComparison.OrdinalIgnoreCase)) return i;
        }

        return -1;
    }

    private static string FormatCalendarSelectionLabel(CalendarEvent item, DateTime nextStart, DateTime now)
    {
        string recurrenceNote = item.Recurrence == CalendarRecurrence.None
            ? string.Empty
            : $" · {CalendarRecurrenceInfo.GetLabel(item.Recurrence).ToLowerInvariant()}";
        return $"{PlannerTextFormatter.FormatWhen(nextStart, now)} — {item.Title}{recurrenceNote}";
    }

    private void ExecuteReminderDeleteSelection(PlannerSelectionItem item)
    {
        if (_reminders is null) return;
        ReminderItem? current = _reminders.GetById(item.Id);
        if (current is null) return;
        DeleteReminderByVoice(current);
    }

    private void ExecuteCalendarDeleteSelection(PlannerSelectionItem item)
    {
        if (_calendar is null) return;
        CalendarEvent? current = _calendar.GetById(item.Id);
        if (current is null) return;
        DeleteCalendarEventByVoice(current);
    }
}
