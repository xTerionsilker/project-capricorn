using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ProgramAndProcessServiceTests
{
    [Fact]
    public void ProgramLauncherService_BuildSearchTerms_MapsRussianSynonyms()
    {
        List<string> chromeTerms = ProgramLauncherService.BuildSearchTerms("хром");
        Assert.Contains("chrome", chromeTerms);

        List<string> notepadTerms = ProgramLauncherService.BuildSearchTerms("блокнот");
        Assert.Contains("notepad", notepadTerms);
    }

    [Theory]
    [InlineData("валорант", "valorant")]
    [InlineData("роблокс", "roblox")]
    [InlineData("твич", "twitch")]
    [InlineData("фотошоп", "photoshop")]
    [InlineData("блендер", "blender")]
    [InlineData("пайчарм", "pycharm")]
    [InlineData("антигравити", "antigravity")]
    [InlineData("телеграм десктоп", "telegram desktop")]
    public void ProgramLauncherService_BuildSearchTerms_TranscribesRussianToEnglish(string query, string expectedTerm)
    {
        List<string> terms = ProgramLauncherService.BuildSearchTerms(query);
        Assert.Contains(expectedTerm, terms, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProcessKillerService_SearchFromSnapshots_MatchesTranscribedRussianQueries()
    {
        var snapshots = new (int Id, string Name, string Title)[]
        {
            (101, "blender", "Blender 4.2"),
            (102, "RobloxPlayerBeta", "Roblox"),
            (103, "VALORANT", "VALORANT")
        };

        IReadOnlyList<ProcessCandidate> blender = ProcessKillerService.SearchFromSnapshots(snapshots, "блендер", 5);
        Assert.Single(blender);
        Assert.Equal("blender", blender[0].ProcessName);

        IReadOnlyList<ProcessCandidate> roblox = ProcessKillerService.SearchFromSnapshots(snapshots, "роблокс", 5);
        Assert.Single(roblox);
        Assert.Equal("RobloxPlayerBeta", roblox[0].ProcessName);

        IReadOnlyList<ProcessCandidate> valorant = ProcessKillerService.SearchFromSnapshots(snapshots, "валорант", 5);
        Assert.Single(valorant);
        Assert.Equal("VALORANT", valorant[0].ProcessName);
    }

    [Fact]
    public void ProcessKillerService_SearchFromSnapshots_FiltersProtectedAndLimitsToFive()
    {
        var snapshots = new (int Id, string Name, string Title)[]
        {
            (1, "System", ""),
            (2, "svchost", ""),
            (3, "ProjectCapricorn", "Capricorn"),
            (10, "app1", "App One"),
            (11, "app2", "App Two"),
            (12, "app3", "App Three"),
            (13, "app4", "App Four"),
            (14, "app5", "App Five"),
            (15, "app6", "App Six"),
            (16, "app1", "")
        };

        IReadOnlyList<ProcessCandidate> protectedResult = ProcessKillerService.SearchFromSnapshots(snapshots, "svchost", 5);
        Assert.Empty(protectedResult);

        IReadOnlyList<ProcessCandidate> capriResult = ProcessKillerService.SearchFromSnapshots(snapshots, "ProjectCapricorn", 5);
        Assert.Empty(capriResult);

        IReadOnlyList<ProcessCandidate> appResults = ProcessKillerService.SearchFromSnapshots(snapshots, "app", 5);
        Assert.Equal(5, appResults.Count);
        Assert.Equal("app1", appResults[0].ProcessName);
        Assert.Equal(2, appResults[0].ProcessCount);
    }

    [Fact]
    public void AppSettings_SelfReminderDefaults_Are10To30MinutesAndEnabled()
    {
        var settings = new AppSettings();
        Assert.True(settings.SelfReminderEnabled);
        Assert.Equal(10, settings.SelfReminderMinMinutes);
        Assert.Equal(30, settings.SelfReminderMaxMinutes);
    }

    [Fact]
    public void CapriPhrases_SelfReminderPhrases_HasTenNonEmptyPhrases()
    {
        Assert.Equal(10, CapriPhrases.SelfReminderPhrases.Length);
        Assert.All(CapriPhrases.SelfReminderPhrases, p => Assert.False(string.IsNullOrWhiteSpace(p)));
    }

    [Fact]
    public void CapriPhrases_AllPhrasePools_HaveStrictlyTenUniqueNonEmptyVariants()
    {
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var stringArrayFields = typeof(CapriPhrases).GetFields(flags);

        int checkedPools = 0;
        foreach (var field in stringArrayFields)
        {
            if (field.FieldType == typeof(string[]))
            {
                var pool = Assert.IsType<string[]>(field.GetValue(null));
                Assert.True(pool.Length == 10, $"Pool '{field.Name}' has {pool.Length} variants, expected strictly 10.");
                Assert.All(pool, p => Assert.False(string.IsNullOrWhiteSpace(p)));
                Assert.Equal(pool.Length, new System.Collections.Generic.HashSet<string>(pool).Count);
                checkedPools++;
            }
            else if (field.FieldType == typeof((string Title, string Message)[]))
            {
                var pool = Assert.IsType<(string Title, string Message)[]>(field.GetValue(null));
                Assert.True(pool.Length == 10, $"Pool '{field.Name}' has {pool.Length} variants, expected strictly 10.");
                Assert.All(pool, item =>
                {
                    Assert.False(string.IsNullOrWhiteSpace(item.Title));
                    Assert.False(string.IsNullOrWhiteSpace(item.Message));
                });
                Assert.Equal(pool.Length, new System.Collections.Generic.HashSet<(string, string)>(pool).Count);
                checkedPools++;
            }
        }

        Assert.True(checkedPools >= 50, $"Expected at least 50 phrase pools, found {checkedPools}.");

        foreach (var prop in typeof(CapriPhrases).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            if (prop.PropertyType == typeof(string))
            {
                string? value = prop.GetValue(null) as string;
                Assert.False(string.IsNullOrWhiteSpace(value), $"Property '{prop.Name}' returned empty string.");
            }
        }
    }

    [Fact]
    public void ProgramLauncherService_ComputeMatchScore_RanksExactPrefixContainsAndMultiWord()
    {
        var terms = ProgramLauncherService.CompileSearchTerms(["visual studio code", "telegram desktop"]);

        Assert.Equal(100, ProgramLauncherService.ComputeMatchScore("Visual Studio Code", "code", terms));
        Assert.Equal(80, ProgramLauncherService.ComputeMatchScore("Visual Studio Code Insiders", "code", terms));
        Assert.Equal(60, ProgramLauncherService.ComputeMatchScore("Microsoft Visual Studio Code", "devenv", terms));
        Assert.Equal(45, ProgramLauncherService.ComputeMatchScore("Desktop Client for Telegram", "app", terms));
        Assert.Equal(0, ProgramLauncherService.ComputeMatchScore("Notepad", "notepad", terms));
    }
}