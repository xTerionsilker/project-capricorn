using System.Collections.Frozen;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public static class PlannerTimeParser
{
    private static readonly FrozenDictionary<string, int> NumberWords =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["ноль"] = 0, ["нуль"] = 0,
            ["один"] = 1, ["одна"] = 1, ["одно"] = 1,
            ["два"] = 2, ["две"] = 2,
            ["три"] = 3, ["четыре"] = 4, ["пять"] = 5, ["шесть"] = 6,
            ["семь"] = 7, ["восемь"] = 8, ["девять"] = 9,
            ["десять"] = 10, ["одиннадцать"] = 11, ["двенадцать"] = 12,
            ["тринадцать"] = 13, ["четырнадцать"] = 14, ["пятнадцать"] = 15,
            ["шестнадцать"] = 16, ["семнадцать"] = 17, ["восемнадцать"] = 18, ["девятнадцать"] = 19,
            ["двадцать"] = 20, ["тридцать"] = 30, ["сорок"] = 40, ["пятьдесят"] = 50,
            ["шестьдесят"] = 60, ["семьдесят"] = 70, ["восемьдесят"] = 80, ["девяносто"] = 90,
            ["сто"] = 100, ["двести"] = 200, ["триста"] = 300, ["четыреста"] = 400,
            ["пятьсот"] = 500, ["шестьсот"] = 600, ["семьсот"] = 700, ["восемьсот"] = 800, ["девятьсот"] = 900
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, int> MonthWords =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["январь"] = 1, ["января"] = 1,
            ["февраль"] = 2, ["февраля"] = 2,
            ["март"] = 3, ["марта"] = 3,
            ["апрель"] = 4, ["апреля"] = 4,
            ["май"] = 5, ["мая"] = 5,
            ["июнь"] = 6, ["июня"] = 6,
            ["июль"] = 7, ["июля"] = 7,
            ["август"] = 8, ["августа"] = 8,
            ["сентябрь"] = 9, ["сентября"] = 9,
            ["октябрь"] = 10, ["октября"] = 10,
            ["ноябрь"] = 11, ["ноября"] = 11,
            ["декабрь"] = 12, ["декабря"] = 12
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, DayOfWeek> WeekdayWords =
        new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        {
            ["понедельник"] = DayOfWeek.Monday, ["понедельника"] = DayOfWeek.Monday, ["понедельнику"] = DayOfWeek.Monday,
            ["вторник"] = DayOfWeek.Tuesday, ["вторника"] = DayOfWeek.Tuesday, ["вторнику"] = DayOfWeek.Tuesday,
            ["среда"] = DayOfWeek.Wednesday, ["среду"] = DayOfWeek.Wednesday, ["среды"] = DayOfWeek.Wednesday,
            ["четверг"] = DayOfWeek.Thursday, ["четверга"] = DayOfWeek.Thursday, ["четвергу"] = DayOfWeek.Thursday,
            ["пятница"] = DayOfWeek.Friday, ["пятницу"] = DayOfWeek.Friday, ["пятницы"] = DayOfWeek.Friday,
            ["суббота"] = DayOfWeek.Saturday, ["субботу"] = DayOfWeek.Saturday, ["субботы"] = DayOfWeek.Saturday,
            ["воскресенье"] = DayOfWeek.Sunday, ["воскресенье"] = DayOfWeek.Sunday, ["воскресенья"] = DayOfWeek.Sunday
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> MinuteUnits =
        Freeze("минута", "минуты", "минут", "минуту", "мин");
    private static readonly FrozenSet<string> HourUnits =
        Freeze("час", "часа", "часов");
    private static readonly FrozenSet<string> DayUnits =
        Freeze("день", "дня", "дней");
    private static readonly FrozenSet<string> WeekUnits =
        Freeze("неделя", "недели", "недель", "неделю");

    private static FrozenSet<string> Freeze(params string[] values) =>
        values.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static bool TryExtractSchedule(string? input, DateTime now, out DateTime dueAt, out string remaining)
    {
        dueAt = default;
        remaining = string.Empty;
        (string[] original, string[] lower) = Tokenize(input);
        if (lower.Length == 0) return false;

        DateTime localNow = ReminderService.AsLocalWall(now);
        bool[] consumed = new bool[lower.Length];

        if (TryExtractRelative(lower, localNow, consumed, out DateTime relativeDue))
        {
            dueAt = relativeDue;
            remaining = BuildRemaining(original, lower, consumed);
            return true;
        }

        DateTime? datePart = null;
        bool dateIsWeekday = false;

        // «5 мая»
        for (int i = 0; i < lower.Length && datePart is null; i++)
        {
            if (!TryParseNumberAt(lower, i, out int day, out int numberLength) || day is < 1 or > 31) continue;
            int monthIndex = i + numberLength;
            if (monthIndex >= lower.Length || !MonthWords.TryGetValue(lower[monthIndex], out int month)) continue;
            if (!TryBuildDate(localNow.Year, month, day, out DateTime candidate)) continue;

            if (candidate.Date < localNow.Date)
            {
                if (!TryBuildDate(localNow.Year + 1, month, day, out candidate)) continue;
            }

            datePart = candidate;
            for (int k = i; k <= monthIndex; k++) consumed[k] = true;
        }

        // «сегодня / завтра / послезавтра»
        if (datePart is null)
        {
            for (int i = 0; i < lower.Length; i++)
            {
                int offset = lower[i] switch
                {
                    "сегодня" => 0,
                    "завтра" => 1,
                    "послезавтра" => 2,
                    _ => -1
                };
                if (offset < 0) continue;

                datePart = localNow.Date.AddDays(offset);
                consumed[i] = true;
                break;
            }
        }

        // «в понедельник»
        if (datePart is null)
        {
            for (int i = 0; i < lower.Length; i++)
            {
                if (!WeekdayWords.TryGetValue(lower[i], out DayOfWeek weekday)) continue;

                int offset = ((int)weekday - (int)localNow.DayOfWeek + 7) % 7;
                datePart = localNow.Date.AddDays(offset);
                dateIsWeekday = true;
                consumed[i] = true;
                if (i > 0 && lower[i - 1] == "в" && !consumed[i - 1]) consumed[i - 1] = true;
                break;
            }
        }

        TimeSpan? timePart = FindTimeExpression(lower, consumed, out List<int> timeTokens);
        foreach (int index in timeTokens) consumed[index] = true;

        if (datePart is { } date)
        {
            TimeSpan time = timePart ?? new TimeSpan(9, 0, 0);
            dueAt = ReminderService.AsLocalWall(date.Add(time));
            if (dateIsWeekday && dueAt <= localNow) dueAt = dueAt.AddDays(7);
        }
        else if (timePart is { } timeOnly)
        {
            dueAt = ReminderService.AsLocalWall(localNow.Date.Add(timeOnly));
            if (dueAt <= localNow) dueAt = dueAt.AddDays(1);
        }
        else
        {
            return false;
        }

        remaining = BuildRemaining(original, lower, consumed);
        return true;
    }

    public static bool TryExtractRecurrence(string? input, out string remaining, out CalendarRecurrence recurrence)
    {
        remaining = string.Empty;
        recurrence = CalendarRecurrence.None;
        (string[] original, string[] lower) = Tokenize(input);
        if (lower.Length == 0) return false;

        bool[] consumed = new bool[lower.Length];
        bool found = false;

        for (int i = 0; i < lower.Length; i++)
        {
            switch (lower[i])
            {
                case "ежедневно":
                    recurrence = CalendarRecurrence.Daily;
                    consumed[i] = true;
                    found = true;
                    break;
                case "еженедельно":
                    recurrence = CalendarRecurrence.Weekly;
                    consumed[i] = true;
                    found = true;
                    break;
                case "ежемесячно":
                    recurrence = CalendarRecurrence.Monthly;
                    consumed[i] = true;
                    found = true;
                    break;
                case "каждый":
                case "каждую":
                case "каждое":
                case "каждая":
                    if (i + 1 >= lower.Length) break;
                    string next = lower[i + 1];
                    if (next is "день" or "утро" or "вечер")
                    {
                        recurrence = CalendarRecurrence.Daily;
                        consumed[i] = consumed[i + 1] = true;
                        found = true;
                    }
                    else if (next == "неделю" || next == "неделя")
                    {
                        recurrence = CalendarRecurrence.Weekly;
                        consumed[i] = consumed[i + 1] = true;
                        found = true;
                    }
                    else if (next == "месяц")
                    {
                        recurrence = CalendarRecurrence.Monthly;
                        consumed[i] = consumed[i + 1] = true;
                        found = true;
                    }
                    else if (WeekdayWords.ContainsKey(next))
                    {
                        // День недели оставляем: по нему расписание вычислит дату первого вхождения.
                        recurrence = CalendarRecurrence.Weekly;
                        consumed[i] = true;
                        found = true;
                    }

                    break;
            }
        }

        remaining = BuildRemaining(original, lower, consumed);
        return found;
    }

    public static bool TryExtractDuration(string? input, out string remaining, out TimeSpan? duration)
    {
        remaining = string.Empty;
        duration = null;
        (string[] original, string[] lower) = Tokenize(input);
        if (lower.Length == 0) return false;

        bool[] consumed = new bool[lower.Length];
        for (int i = 0; i < lower.Length - 1; i++)
        {
            if (lower[i] != "на") continue;
            if (!TryParseDurationAt(lower, i + 1, out TimeSpan span, out int length)) continue;

            duration = span;
            consumed[i] = true;
            for (int k = i + 1; k < i + 1 + length && k < lower.Length; k++) consumed[k] = true;
            break;
        }

        remaining = BuildRemaining(original, lower, consumed);
        return duration is not null;
    }

    public static bool TryParseDurationText(string? input, out TimeSpan duration)
    {
        duration = default;
        (string[] _, string[] lower) = Tokenize(input);
        if (lower.Length == 0) return false;
        return TryParseDurationAt(lower, 0, out duration, out _);
    }

    private static bool TryExtractRelative(string[] lower, DateTime now, bool[] consumed, out DateTime dueAt)
    {
        dueAt = default;
        for (int i = 0; i < lower.Length; i++)
        {
            if (lower[i] != "через" || i + 1 >= lower.Length) continue;
            if (!TryParseDurationAt(lower, i + 1, out TimeSpan span, out int length)) continue;
            if (span <= TimeSpan.Zero || span > TimeSpan.FromDays(3660)) continue;

            for (int k = i; k < i + 1 + length && k < lower.Length; k++) consumed[k] = true;
            dueAt = ReminderService.AsLocalWall(now.Add(span));
            return true;
        }

        return false;
    }

    private static TimeSpan? FindTimeExpression(string[] lower, bool[] alreadyConsumed, out List<int> tokens)
    {
        tokens = [];
        for (int i = 0; i < lower.Length; i++)
        {
            if (alreadyConsumed[i]) continue;

            // «18:30» (допустим и слитный предлог «в18:30»)
            string token = lower[i];
            string clockToken = token.Length > 1 && token[0] == 'в' && token[1..].Contains(':')
                ? token[1..]
                : token;
            if (TryParseClockToken(clockToken, out TimeSpan clock))
            {
                tokens = i > 0 && lower[i - 1] == "в" && !alreadyConsumed[i - 1]
                    ? [i - 1, i]
                    : [i];
                return clock;
            }

            // «в 9», «в девять вечера», «в 9 часов 30 минут»
            if (token == "в" && TryParseHourAt(lower, i + 1, out int hour, out int hourLength))
            {
                int end = i + 1 + hourLength;
                int minute = 0;
                var used = new List<int> { i };
                for (int k = i + 1; k < end; k++) used.Add(k);

                if (end < lower.Length && IsHourUnitOrClockWord(lower[end]))
                {
                    used.Add(end);
                    end++;
                }

                if (TryParseNumberAt(lower, end, out int minuteValue, out int minuteLength)
                    && end + minuteLength < lower.Length
                    && MinuteUnits.Contains(lower[end + minuteLength])
                    && minuteValue is >= 0 and <= 59)
                {
                    minute = minuteValue;
                    for (int k = end; k < end + minuteLength + 1; k++) used.Add(k);
                    end += minuteLength + 1;
                }

                int? adjustedHour = ApplyAmPm(hour, lower, end, used, out int ampmLength);
                if (adjustedHour is null) continue;
                end += ampmLength;

                if (adjustedHour is >= 0 and <= 23)
                {
                    tokens = used;
                    return new TimeSpan(adjustedHour.Value, minute, 0);
                }

                continue;
            }

            // «9 вечера» без предлога
            if (TryParseHourAt(lower, i, out int bareHour, out int bareLength))
            {
                int end = i + bareLength;
                var used = new List<int>();
                for (int k = i; k < end; k++) used.Add(k);
                int? adjustedHour = ApplyAmPm(bareHour, lower, end, used, out int ampmLength);
                if (adjustedHour is >= 0 and <= 23 && ampmLength > 0)
                {
                    tokens = used;
                    return new TimeSpan(adjustedHour.Value, 0, 0);
                }
            }
        }

        return null;
    }

    private static bool IsHourUnitOrClockWord(string token) =>
        HourUnits.Contains(token) || token is "часов" || token is "часа";

    private static int? ApplyAmPm(int hour, string[] lower, int index, List<int> used, out int consumedLength)
    {
        consumedLength = 0;
        if (index >= lower.Length) return hour;

        int? adjusted = lower[index] switch
        {
            "утра" => hour == 12 ? 0 : hour,
            "дня" => hour < 12 ? hour + 12 : hour,
            "вечера" => hour < 12 ? hour + 12 : hour,
            "ночи" => hour == 12 ? 0 : hour,
            _ => hour
        };
        if (adjusted == hour && lower[index] is not ("утра" or "дня" or "вечера" or "ночи")) return hour;

        used.Add(index);
        consumedLength = 1;
        return adjusted;
    }

    private static bool TryParseClockToken(string token, out TimeSpan time)
    {
        time = default;
        int colon = token.IndexOf(':');
        if (colon <= 0 || colon != token.LastIndexOf(':') || colon == token.Length - 1) return false;
        if (!int.TryParse(token[..colon], out int hour) || !int.TryParse(token[(colon + 1)..], out int minute)) return false;
        if (hour is < 0 or > 23 || minute is < 0 or > 59) return false;

        time = new TimeSpan(hour, minute, 0);
        return true;
    }

    private static bool TryParseHourAt(string[] lower, int index, out int hour, out int length)
    {
        hour = 0;
        length = 0;
        if (index >= lower.Length) return false;
        if (!TryParseNumberAt(lower, index, out int value, out length)) return false;
        if (value is < 0 or > 23) return false;

        hour = value;
        return true;
    }

    private static bool TryParseDurationAt(string[] lower, int index, out TimeSpan duration, out int length)
    {
        duration = default;
        length = 0;
        if (index >= lower.Length) return false;

        if (lower[index] == "полчаса")
        {
            duration = TimeSpan.FromMinutes(30);
            length = 1;
            return true;
        }

        // «через час» / «на минуту» — единица без числа означает одну единицу.
        if (TryUnitMultiplier(lower[index], out TimeSpan single) && lower[index] is "минуту" or "час")
        {
            duration = single;
            length = 1;
            return true;
        }

        if (!TryParseNumberAt(lower, index, out int value, out int numberLength)) return false;
        int unitIndex = index + numberLength;
        if (unitIndex >= lower.Length || !TryUnitMultiplier(lower[unitIndex], out TimeSpan unit)) return false;
        if (value <= 0) return false;

        duration = TimeSpan.FromTicks(unit.Ticks * value);
        length = numberLength + 1;
        return true;
    }

    private static bool TryUnitMultiplier(string token, out TimeSpan unit)
    {
        unit = default;
        if (MinuteUnits.Contains(token)) { unit = TimeSpan.FromMinutes(1); return true; }
        if (HourUnits.Contains(token)) { unit = TimeSpan.FromHours(1); return true; }
        if (DayUnits.Contains(token)) { unit = TimeSpan.FromDays(1); return true; }
        if (WeekUnits.Contains(token)) { unit = TimeSpan.FromDays(7); return true; }
        return false;
    }

    internal static bool TryParseNumberAt(string[] lower, int index, out int value, out int length)
    {
        value = 0;
        length = 0;
        if (index >= lower.Length) return false;

        string token = lower[index];
        if (token.Length > 0 && token.All(char.IsDigit) && int.TryParse(token, out int numeric))
        {
            value = numeric;
            length = 1;
            return true;
        }

        int sum = 0;
        int parts = 0;
        for (int i = index; i < lower.Length && parts < 3; i++)
        {
            if (!NumberWords.TryGetValue(lower[i], out int part)) break;
            sum += part;
            parts++;
        }

        if (parts == 0) return false;
        value = sum;
        length = parts;
        return true;
    }

    private static bool TryBuildDate(int year, int month, int day, out DateTime date)
    {
        date = default;
        if (day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
        date = new DateTime(year, month, day);
        return true;
    }

    private static string BuildRemaining(string[] original, string[] lower, bool[] consumed)
    {
        var keptIndexes = new List<int>();
        for (int i = 0; i < lower.Length; i++)
        {
            if (!consumed[i]) keptIndexes.Add(i);
        }

        while (keptIndexes.Count > 0 && lower[keptIndexes[0]] is "мне" or "пожалуйста") keptIndexes.RemoveAt(0);
        while (keptIndexes.Count > 0 && lower[keptIndexes[^1]] == "пожалуйста") keptIndexes.RemoveAt(keptIndexes.Count - 1);
        return string.Join(' ', keptIndexes.Select(index => original[index])).Trim();
    }

    private static (string[] Original, string[] Lower) Tokenize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return ([], []);

        var chars = new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            chars[i] = char.IsLetterOrDigit(c) || c == ':' ? c : ' ';
        }

        string[] original = new string(chars)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(token => token.Trim(':'))
            .Where(token => token.Length > 0)
            .ToArray();
        string[] lower = original.Select(token => token.ToLowerInvariant()).ToArray();
        return (original, lower);
    }
}
