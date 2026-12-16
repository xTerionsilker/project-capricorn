using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class VoiceTextNormalizerTests
{
    [Theory]
    [InlineData("Капри, Пауза!", "капри пауза")]
    [InlineData("Ёлка  ЁЖ", "елка еж")]
    [InlineData("  --  ", "")]
    [InlineData("", "")]
    [InlineData("  Следующий   Трек  ", "следующий трек")]
    public void Normalize_LowercasesStripsPunctuationAndFoldsYo(string input, string expected)
    {
        Assert.Equal(expected, VoiceTextNormalizer.Normalize(input));
    }

    [Theory]
    [InlineData("пауза", "пауса")]
    [InlineData("капри", "capri")]
    [InlineData("каприкорн", "capricorn")]
    [InlineData("громкость", "громкост")]
    [InlineData("следующий", "следующый")]
    public void PhoneticSkeleton_DevoicingBreakageAndCrossScript_Match(string expectedWord, string actualWord)
    {
        Assert.Equal(
            VoiceTextNormalizer.PhoneticSkeleton(expectedWord),
            VoiceTextNormalizer.PhoneticSkeleton(actualWord));
    }

    [Fact]
    public void ConsonantSkeleton_PauseMatchesAcrossScripts()
    {
        Assert.Equal(
            VoiceTextNormalizer.ConsonantSkeleton("пауза"),
            VoiceTextNormalizer.ConsonantSkeleton("pause"));
    }

    [Theory]
    [InlineData("следующую", "следующая", "следующ")]
    [InlineData("паузу", "пауза", "пауз")]
    [InlineData("громче", "громче", "громч")]
    [InlineData("стоп", "стоп", "стоп")]
    public void Stem_StripsCommonEndings(string word, string sameStemWord, string expectedStem)
    {
        Assert.Equal(expectedStem, VoiceTextNormalizer.Stem(word));
        Assert.Equal(expectedStem, VoiceTextNormalizer.Stem(sameStemWord));
    }

    [Fact]
    public void DamerauLevenshtein_CountsSubstitutionDeletionAndTransposition()
    {
        Assert.Equal(0, VoiceTextNormalizer.DamerauLevenshtein("капри", "капри", 3));
        Assert.Equal(1, VoiceTextNormalizer.DamerauLevenshtein("капри", "кабри", 3));
        Assert.Equal(1, VoiceTextNormalizer.DamerauLevenshtein("капри", "каприн", 3));
        Assert.Equal(1, VoiceTextNormalizer.DamerauLevenshtein("abc", "acb", 3));
        Assert.Equal(4, VoiceTextNormalizer.DamerauLevenshtein("abc", "wxyz", 3));
    }

    [Theory]
    [InlineData("пауза", "павуза", true)]
    [InlineData("пауза", "паузу", true)]
    [InlineData("открой", "открий", true)]
    [InlineData("следующий", "предыдущий", false)]
    [InlineData("пауза", "погода", false)]
    public void TokensSimilar_MispronunciationsMatchDistantWordsDoNot(string a, string b, bool expected)
    {
        Assert.Equal(expected, VoiceTextNormalizer.TokensSimilar(a, b));
    }

    [Fact]
    public void TokenSimilarity_DevoicedVariantScoresHigh()
    {
        Assert.True(VoiceTextNormalizer.TokenSimilarity("пауза", "пауса") >= 0.85);
        Assert.True(VoiceTextNormalizer.TokenSimilarity("пауза", "павуза") >= 0.80);
        Assert.Equal(0, VoiceTextNormalizer.TokenSimilarity("пауза", "погода"));
    }
}
