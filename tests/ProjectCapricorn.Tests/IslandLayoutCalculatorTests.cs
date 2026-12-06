using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class IslandLayoutCalculatorTests
{
    private static readonly ScreenBounds Work = new(100, 40, 1600, 900);

    [Fact]
    public void Arrange_StacksVisibleIslands_WithoutOverlapAndRightAligned()
    {
        var items = new[]
        {
            new IslandLayoutItem("music", 312, 48, true),
            new IslandLayoutItem("battery", 312, 72, true),
            new IslandLayoutItem("perf", 312, 104, true),
        };

        var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);

        Assert.Equal(3, result.Count);
        Assert.All(result, p => Assert.Equal(Work.Left + Work.Width - 16 - 312, p.Left));
        Assert.Equal(Work.Top + 16, result[0].Top);
        Assert.Equal(Work.Top + 16 + 48 + 8, result[1].Top);
        Assert.Equal(Work.Top + 16 + 48 + 8 + 72 + 8, result[2].Top);
        for (int i = 1; i < result.Count; i++)
        {
            Assert.True(result[i - 1].Top + result[i - 1].Height <= result[i].Top);
        }
    }

    [Fact]
    public void Arrange_SkipsHiddenAndEmptyIslands()
    {
        var items = new[]
        {
            new IslandLayoutItem("music", 312, 48, false),
            new IslandLayoutItem("battery", 312, 72, true),
            new IslandLayoutItem("perf", 0, 104, true),
        };

        var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);

        var single = Assert.Single(result);
        Assert.Equal("battery", single.Key);
        Assert.Equal(Work.Top + 16, single.Top);
    }

    [Fact]
    public void Arrange_WhenStackTooTall_ShrinksGapsAndKeepsModulesInsideWorkArea()
    {
        var items = new[]
        {
            new IslandLayoutItem("a", 312, 300, true),
            new IslandLayoutItem("b", 312, 300, true),
            new IslandLayoutItem("c", 312, 300, true),
        };

        var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);

        Assert.Equal(3, result.Count);
        Assert.All(result, p => Assert.True(p.Top >= Work.Top));
        for (int i = 1; i < result.Count; i++)
        {
            Assert.True(result[i - 1].Top + result[i - 1].Height <= result[i].Top);
        }
    }

    [Fact]
    public void Arrange_EmptyInputs_ReturnsEmpty()
    {
        Assert.Empty(IslandLayoutCalculator.Arrange([], Work, 16, 16, 8));
        Assert.Empty(IslandLayoutCalculator.Arrange(
            [new IslandLayoutItem("a", 312, 48, true)], default, 16, 16, 8));
    }
}
