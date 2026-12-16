using System.Text;

namespace ProjectCapricorn.Services;

/// <summary>
/// Единая нормализация голосового текста и фонетика для нечёткого распознавания команд:
/// общий вход для wake-word детектора, диспетчера команд и выбора по номеру.
/// </summary>
internal static class VoiceTextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;

        var builder = new StringBuilder(text.Length);
        bool lastWasSpace = true;
        foreach (char c in text)
        {
            char lowered = char.ToLowerInvariant(c == 'ё' ? 'е' : c == 'Ё' ? 'Е' : c);
            if (char.IsLetterOrDigit(lowered))
            {
                builder.Append(lowered);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().Trim();
    }

    public static string[] Tokenize(string? text)
    {
        string normalized = Normalize(text);
        return normalized.Length == 0 ? [] : normalized.Split(' ');
    }

    // Фонетический скелет: слово сводится к кодам классов звуков, поэтому «пауза», «павуза»
    // и «pause» дают одинаковый скелет, а аканье (а/о) и оглушение (б/п, в/ф, …) не мешают матчу.
    public static string PhoneticSkeleton(string? token) => BuildSkeleton(token, consonantsOnly: false);

    public static string ConsonantSkeleton(string? token) => BuildSkeleton(token, consonantsOnly: true);

    private static string BuildSkeleton(string? token, bool consonantsOnly)
    {
        if (string.IsNullOrWhiteSpace(token)) return string.Empty;

        string word = token.Trim().ToLowerInvariant().Replace('ё', 'е');
        var builder = new StringBuilder(word.Length);
        int i = 0;
        while (i < word.Length)
        {
            char c = word[i];
            string? code = null;
            int consumed = 1;

            if (i + 3 <= word.Length && word.AsSpan(i, 3).SequenceEqual("tch".AsSpan())) { code = "C"; consumed = 3; }
            else if (i + 4 <= word.Length && word.AsSpan(i, 4).SequenceEqual("shch".AsSpan())) { code = "S"; consumed = 4; }
            else if (i + 2 <= word.Length)
            {
                ReadOnlySpan<char> pair = word.AsSpan(i, 2);
                if (pair.SequenceEqual("sh".AsSpan()) || pair.SequenceEqual("zh".AsSpan())) { code = "S"; consumed = 2; }
                else if (pair.SequenceEqual("ch".AsSpan())) { code = "C"; consumed = 2; }
                else if (pair.SequenceEqual("ts".AsSpan())) { code = "X"; consumed = 2; }
            }

            code ??= c switch
            {
                'б' or 'п' or 'b' or 'p' => "P",
                'в' or 'ф' or 'v' or 'f' or 'w' => "F",
                'г' or 'к' or 'g' or 'k' or 'c' or 'q' => "K",
                'д' or 'т' or 'd' or 't' => "T",
                'ж' or 'ш' or 'щ' => "S",
                'з' or 'с' or 'z' or 's' => "Z",
                'х' or 'h' => "H",
                'н' or 'n' => "N",
                'м' or 'm' => "M",
                'р' or 'r' => "R",
                'л' or 'l' => "L",
                'й' or 'j' or 'y' => "J",
                'ч' => "C",
                'ц' => "X",
                'а' or 'о' or 'a' or 'o' or 'я' => "A",
                'е' or 'и' or 'э' or 'ы' or 'e' or 'i' => "E",
                'у' or 'ю' or 'u' => "U",
                'ь' or 'ъ' => string.Empty,
                'x' => "KS",
                _ => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c).ToString() : string.Empty
            };

            if (code.Length > 0 && !(consonantsOnly && code is "A" or "E" or "I" or "U"))
            {
                foreach (char codeChar in code)
                {
                    if (builder.Length == 0 || builder[^1] != codeChar)
                    {
                        builder.Append(codeChar);
                    }
                }
            }

            i += consumed;
        }

        return builder.ToString();
    }

    public static string Stem(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return string.Empty;

        string word = token.Trim().ToLowerInvariant().Replace('ё', 'е');
        foreach (string suffix in StemSuffixes)
        {
            if (word.Length - suffix.Length >= 3 && word.EndsWith(suffix, StringComparison.Ordinal))
            {
                return word[..^suffix.Length];
            }
        }

        return word;
    }

    private static readonly string[] StemSuffixes =
    [
        "ого", "его", "ому", "ему", "ыми", "ими", "ешь", "ете", "ость",
        "ым", "ом", "ах", "ях", "ов", "ев", "ам", "ям", "ть", "ти", "ем", "ет", "ут", "ют",
        "ая", "яя", "ую", "юю", "ое", "ее", "ые", "ие", "ый", "ий", "ой", "ать", "ять",
        "ю", "у", "а", "я", "е", "о", "и", "ы"
    ];

    public static double TokenSimilarity(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return 0;
        if (string.Equals(a, b, StringComparison.Ordinal)) return 1;

        string skeletonA = PhoneticSkeleton(a);
        string skeletonB = PhoneticSkeleton(b);
        if (skeletonA.Length > 0 && skeletonA == skeletonB) return 0.92;

        string stemA = Stem(a);
        if (stemA.Length >= 3 && stemA == Stem(b)) return 0.88;

        string consonantsA = ConsonantSkeleton(a);
        if (consonantsA.Length >= 2 && consonantsA == ConsonantSkeleton(b)) return 0.85;

        int distance = DamerauLevenshtein(a, b, AllowedDistance(Math.Max(a.Length, b.Length)));
        if (distance > AllowedDistance(Math.Max(a.Length, b.Length))) return 0;

        int maxLength = Math.Max(a.Length, b.Length);
        return Math.Max(0.5, 1.0 - (double)distance / maxLength);
    }

    public static bool TokensSimilar(string? a, string? b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        if (string.Equals(a, b, StringComparison.Ordinal)) return true;

        string skeletonA = PhoneticSkeleton(a);
        if (skeletonA.Length > 0 && skeletonA == PhoneticSkeleton(b)) return true;

        string stemA = Stem(a);
        if (stemA.Length >= 3 && stemA == Stem(b)) return true;

        string consonantsA = ConsonantSkeleton(a);
        if (consonantsA.Length >= 2 && consonantsA == ConsonantSkeleton(b)) return true;

        int maxLength = Math.Max(a.Length, b.Length);
        return DamerauLevenshtein(a, b, AllowedDistance(maxLength)) <= AllowedDistance(maxLength);
    }

    public static int AllowedDistance(int maxLength) => maxLength <= 3 ? 0 : maxLength <= 5 ? 1 : 2;

    // Расстояние Дамерау–Левенштейна (OSA) с отсечением: если правок больше maxDistance, возвращаем maxDistance+1.
    public static int DamerauLevenshtein(string a, string b, int maxDistance)
    {
        if (a == b) return 0;
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;
        if (Math.Abs(a.Length - b.Length) > maxDistance) return maxDistance + 1;

        int[,] d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) d[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                int value = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    value = Math.Min(value, d[i - 2, j - 2] + 1);
                }

                d[i, j] = value;
            }
        }

        return d[a.Length, b.Length];
    }
}
