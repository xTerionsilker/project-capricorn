using System.Collections.Frozen;

namespace ProjectCapricorn.Services;

internal enum VoiceIntentRisk
{
    Safe,
    Medium,
    Dangerous
}

internal sealed record VoiceIntent(
    string Id,
    string DisplayName,
    IReadOnlyList<string> Aliases,
    VoiceIntentRisk Risk,
    IReadOnlyList<string>? KeywordStems = null);

internal sealed record VoiceIntentMatch(VoiceIntent Intent, double Score, string MatchedAlias);

internal sealed record FuzzyMatchResult(VoiceIntentMatch? Best, VoiceIntentMatch? RunnerUp);

/// <summary>
/// Чистый матчер нечётких команд: скоринг фразы против алиасов интентов
/// (токеновое выравнивание + фонетика/стемы) и поиск по ключевым основам.
/// Было ли совпадение уверенным — решает вызывающий диспетчер по Best/RunnerUp.
/// </summary>
internal static class FuzzyIntentMatcher
{
    public const double ExecuteConfidence = 0.80;
    public const double SuggestConfidence = 0.70;
    public const double AmbiguityMargin = 0.07;

    private const double UniqueStemScore = 0.84;
    private const double SharedStemScore = 0.76;

    private static readonly FrozenSet<string> FillerTokens = new[]
    {
        "пожалуйста", "ну", "эй", "ок", "окей", "давай", "слушай",
        "капри", "каприкорн", "capri", "capricorn", "любимая", "милая",
        "сделай", "сделайте"
    }.ToFrozenSet(StringComparer.Ordinal);

    public static string[] StripFillers(string[] tokens) =>
        tokens.Where(token => !FillerTokens.Contains(token)).ToArray();

    public static FuzzyMatchResult Match(string[] rawTokens, IReadOnlyList<VoiceIntent> catalog)
    {
        string[] tokens = StripFillers(rawTokens);
        if (tokens.Length == 0 || catalog.Count == 0) return new FuzzyMatchResult(null, null);

        var scored = new List<VoiceIntentMatch>();
        foreach (VoiceIntent intent in catalog)
        {
            double bestScore = 0;
            string bestAlias = intent.DisplayName;

            foreach (string alias in intent.Aliases)
            {
                double score = ScorePhrase(tokens, VoiceTextNormalizer.Tokenize(alias));
                if (score > bestScore)
                {
                    bestScore = score;
                    bestAlias = alias;
                }
            }

            double stemScore = ScoreKeywordStem(tokens, intent, catalog);
            if (stemScore > bestScore)
            {
                bestScore = stemScore;
                bestAlias = intent.DisplayName;
            }

            if (bestScore > 0)
            {
                scored.Add(new VoiceIntentMatch(intent, bestScore, bestAlias));
            }
        }

        scored.Sort((a, b) => b.Score.CompareTo(a.Score));
        VoiceIntentMatch? best = scored.Count > 0 ? scored[0] : null;
        VoiceIntentMatch? runnerUp = scored.Count > 1 ? scored[1] : null;
        return new FuzzyMatchResult(best, runnerUp);
    }

    private static double ScorePhrase(string[] inputTokens, string[] aliasTokens)
    {
        if (aliasTokens.Length == 0 || inputTokens.Length == 0) return 0;

        var used = new bool[inputTokens.Length];
        double matchedSum = 0;
        int matchedCount = 0;

        foreach (string aliasToken in aliasTokens)
        {
            int bestIndex = -1;
            double bestSimilarity = 0;
            for (int i = 0; i < inputTokens.Length; i++)
            {
                if (used[i]) continue;
                double similarity = VoiceTextNormalizer.TokenSimilarity(inputTokens[i], aliasToken);
                if (similarity > bestSimilarity)
                {
                    bestSimilarity = similarity;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0 && bestSimilarity >= 0.5)
            {
                used[bestIndex] = true;
                matchedSum += bestSimilarity;
                matchedCount++;
            }
        }

        if (matchedCount == 0) return 0;

        double score = matchedSum / aliasTokens.Length;
        score -= (aliasTokens.Length - matchedCount) * 0.18;
        int unusedInput = 0;
        for (int i = 0; i < used.Length; i++)
        {
            if (!used[i]) unusedInput++;
        }
        score -= unusedInput * 0.10;
        return Math.Max(0, score);
    }

    private static double ScoreKeywordStem(string[] tokens, VoiceIntent intent, IReadOnlyList<VoiceIntent> catalog)
    {
        if (intent.KeywordStems is null || intent.KeywordStems.Count == 0) return 0;

        foreach (string stem in intent.KeywordStems)
        {
            string normalizedStem = VoiceTextNormalizer.Normalize(stem);
            if (normalizedStem.Length < 4) continue;

            bool hit = tokens.Any(token =>
                token.StartsWith(normalizedStem, StringComparison.Ordinal)
                || VoiceTextNormalizer.Stem(token) == normalizedStem
                || VoiceTextNormalizer.PhoneticSkeleton(token).StartsWith(
                    VoiceTextNormalizer.PhoneticSkeleton(normalizedStem), StringComparison.Ordinal));

            if (!hit) continue;

            bool unique = catalog.All(other =>
                other.Id == intent.Id
                || other.KeywordStems is null
                || !other.KeywordStems.Any(otherStem =>
                    VoiceTextNormalizer.Normalize(otherStem) == normalizedStem));
            return unique ? UniqueStemScore : SharedStemScore;
        }

        return 0;
    }
}
