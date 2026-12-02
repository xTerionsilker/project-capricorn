using System.Collections.Frozen;
using System.Text;

namespace ProjectCapricorn.Services;

internal static class RussianPhoneticTranscriber
{
    private static readonly (string Ru, string En)[] MultiCharRules =
    [
        ("дж", "j"),
        ("тч", "tch"),
        ("кс", "x"),
        ("кв", "qu"),
        ("ай", "y"),
        ("эй", "ay"),
        ("ей", "ey"),
        ("ой", "oy"),
        ("уй", "uy"),
        ("оу", "o"),
        ("ау", "au"),
        ("ш", "sh"),
        ("щ", "sh"),
        ("ч", "ch"),
        ("ж", "zh"),
        ("х", "h"),
        ("ц", "ts"),
        ("я", "ya"),
        ("ё", "yo"),
        ("ю", "yu")
    ];

    private static readonly FrozenDictionary<char, char> BaseCharMap = new Dictionary<char, char>
    {
        ['а'] = 'a', ['б'] = 'b', ['в'] = 'v', ['г'] = 'g', ['д'] = 'd',
        ['е'] = 'e', ['з'] = 'z', ['и'] = 'i', ['й'] = 'y', ['к'] = 'k',
        ['л'] = 'l', ['м'] = 'm', ['н'] = 'n', ['о'] = 'o', ['п'] = 'p',
        ['р'] = 'r', ['с'] = 's', ['т'] = 't', ['у'] = 'u', ['ф'] = 'f',
        ['ы'] = 'y', ['э'] = 'e'
    }.ToFrozenDictionary();

    public static bool ContainsCyrillic(string text)
    {
        foreach (char c in text)
        {
            if (c is >= 'а' and <= 'я' or 'ё' or >= 'А' and <= 'Я' or 'Ё')
            {
                return true;
            }
        }
        return false;
    }

    public static IReadOnlyList<string> Transcribe(string input)
    {
        if (string.IsNullOrWhiteSpace(input) || !ContainsCyrillic(input))
        {
            return [];
        }

        string lower = input.Trim().ToLowerInvariant();
        var results = new List<string>();
        void Add(string value)
        {
            if (!string.IsNullOrWhiteSpace(value) && !results.Contains(value, StringComparer.Ordinal))
            {
                results.Add(value);
            }
        }

        string primary = TranscribeCore(lower, softKAsC: true, vAsW: false);
        Add(primary);
        Add(TranscribeCore(lower, softKAsC: false, vAsW: false));
        Add(TranscribeCore(lower, softKAsC: true, vAsW: true));
        Add(TranscribeCore(lower, softKAsC: false, vAsW: true));

        if (lower.Contains('ф'))
        {
            Add(primary.Replace("f", "ph", StringComparison.Ordinal));
        }

        if (lower.Contains('ч'))
        {
            string withW = TranscribeCore(lower, softKAsC: true, vAsW: true);
            Add(primary.Replace("ch", "tch", StringComparison.Ordinal));
            Add(withW.Replace("ch", "tch", StringComparison.Ordinal));
        }

        if (lower.EndsWith('и') && primary.EndsWith('i'))
        {
            Add(string.Concat(primary.AsSpan(0, primary.Length - 1), "y"));
        }

        if (lower.Contains('и'))
        {
            Add(primary.Replace("i", "ea", StringComparison.Ordinal));
            Add(primary.Replace("i", "ee", StringComparison.Ordinal));
        }

        return results;
    }

    private static string TranscribeCore(string text, bool softKAsC, bool vAsW)
    {
        var sb = new StringBuilder(text.Length * 2);
        int i = 0;

        while (i < text.Length)
        {
            if (text[i] is 'ь' or 'ъ')
            {
                i++;
                continue;
            }

            bool matchedMulti = false;
            foreach (var (ru, en) in MultiCharRules)
            {
                if (i + ru.Length <= text.Length && text.AsSpan(i, ru.Length).SequenceEqual(ru.AsSpan()))
                {
                    if (ru == "ю" && i == 0 && text.Length > 1 && text[1] == 'н')
                    {
                        sb.Append('u');
                    }
                    else
                    {
                        sb.Append(en);
                    }
                    i += ru.Length;
                    matchedMulti = true;
                    break;
                }
            }

            if (matchedMulti) continue;

            char c = text[i];
            if (c == 'в' && vAsW)
            {
                sb.Append('w');
            }
            else if (c == 'к' && softKAsC && IsHardContextForC(text, i))
            {
                sb.Append('c');
            }
            else if (BaseCharMap.TryGetValue(c, out char mapped))
            {
                sb.Append(mapped);
            }
            else
            {
                sb.Append(c);
            }

            i++;
        }

        return sb.ToString();
    }

    private static bool IsHardContextForC(string text, int index)
    {
        if (index + 1 >= text.Length) return false;
        char next = text[index + 1];
        return next is 'а' or 'о' or 'у' or 'л' or 'р';
    }
}