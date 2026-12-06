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

    [Fact]
    public void Arrange_PlacesIslandsAtAllEightAnchors()
    {
        var items = Enum.GetValues<IslandAnchor>()
            .Select(a => new IslandLayoutItem(a.ToString(), 312, 48, true, a))
            .ToArray();

        var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);
        var byKey = result.ToDictionary(p => p.Key);

        Assert.Equal(8, result.Count);
        Assert.Equal(Work.Left + 16, byKey[nameof(IslandAnchor.TopLeft)].Left);
        Assert.Equal(Work.Top + 16, byKey[nameof(IslandAnchor.TopLeft)].Top);
        Assert.Equal(Work.Left + 16, byKey[nameof(IslandAnchor.BottomLeft)].Left);
        Assert.Equal(Work.Top + Work.Height - 16 - 48, byKey[nameof(IslandAnchor.BottomLeft)].Top);
        Assert.Equal(Work.Left + Work.Width - 16 - 312, byKey[nameof(IslandAnchor.TopRight)].Left);
        Assert.Equal(Work.Top + 16, byKey[nameof(IslandAnchor.TopRight)].Top);
        Assert.Equal(Work.Left + Work.Width - 16 - 312, byKey[nameof(IslandAnchor.RightCenter)].Left);
        Assert.Equal(Work.Top + (Work.Height - 48) / 2.0, byKey[nameof(IslandAnchor.RightCenter)].Top);
        Assert.Equal(Work.Left + (Work.Width - 312) / 2.0, byKey[nameof(IslandAnchor.TopCenter)].Left);
        Assert.Equal(Work.Top + (Work.Height - 48) / 2.0, byKey[nameof(IslandAnchor.LeftCenter)].Top);
        Assert.All(result, p => Assert.True(p.Left >= Work.Left && p.Left + p.Width <= Work.Left + Work.Width));
    }

    [Fact]
    public void Arrange_IslandsOnSameAnchor_StackWithoutOverlap()
    {
        var items = new[]
        {
            new IslandLayoutItem("music", 312, 48, true, IslandAnchor.BottomCenter),
            new IslandLayoutItem("battery", 312, 72, true, IslandAnchor.BottomCenter),
            new IslandLayoutItem("perf", 312, 104, true, IslandAnchor.BottomCenter)
        };

        var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);

        Assert.Equal(3, result.Count);
        Assert.Equal(Work.Top + Work.Height - 16 - (48 + 72 + 104 + 16), result[0].Top);
        Assert.Equal(result[0].Top + 48 + 8, result[1].Top);
        Assert.Equal(result[1].Top + 72 + 8, result[2].Top);
        Assert.Equal(Work.Top + Work.Height - 16 - 104, result[2].Top);
        Assert.All(result, p => Assert.Equal(Work.Left + (Work.Width - 312) / 2.0, p.Left));
        for (int i = 1; i < result.Count; i++)
        {
            Assert.True(result[i - 1].Top + result[i - 1].Height <= result[i].Top);
        }
    }

    [Fact]
    public void Arrange_DifferentAnchorsWithIntersectingColumns_ResolveOverlap()
    {
        var compactWork = new ScreenBounds(0, 0, 800, 300);
        var items = new[]
        {
            new IslandLayoutItem("top", 312, 120, true, IslandAnchor.TopLeft),
            new IslandLayoutItem("side", 312, 120, true, IslandAnchor.LeftCenter)
        };

        var result = IslandLayoutCalculator.Arrange(items, compactWork, 16, 16, 8);

        Assert.Equal(2, result.Count);
        Assert.True(result[0].Top + result[0].Height <= result[1].Top);
        Assert.All(result, p => Assert.Equal(compactWork.Left + 16, p.Left));
    }

    [Fact]
    public void Arrange_AnyAnchorCombination_NeverOverlaps()
    {
        IslandAnchor[] anchors = Enum.GetValues<IslandAnchor>();
        double[] heights = [48, 72, 104];

        foreach (IslandAnchor first in anchors)
        {
            foreach (IslandAnchor second in anchors)
            {
                foreach (IslandAnchor third in anchors)
                {
                    IslandAnchor[] chosen = [first, second, third];
                    var items = chosen.Select((a, i) =>
                        new IslandLayoutItem($"island{i}", 312, heights[i], true, a)).ToArray();

                    var result = IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8);
                    for (int i = 0; i < result.Count; i++)
                    {
                        for (int j = i + 1; j < result.Count; j++)
                        {
                            bool overlap =
                                result[i].Left < result[j].Left + result[j].Width &&
                                result[j].Left < result[i].Left + result[i].Width &&
                                result[i].Top < result[j].Top + result[j].Height &&
                                result[j].Top < result[i].Top + result[i].Height;
                            Assert.False(overlap, $"{first}/{second}/{third}: island{i} crosses island{j}");
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void Arrange_HiddenIslandsDoNotAffectOtherAnchors()
    {
        var items = new[]
        {
            new IslandLayoutItem("hidden", 312, 300, false, IslandAnchor.TopLeft),
            new IslandLayoutItem("visible", 312, 48, true, IslandAnchor.BottomRight)
        };

        var single = Assert.Single(IslandLayoutCalculator.Arrange(items, Work, 16, 16, 8));
        Assert.Equal("visible", single.Key);
        Assert.Equal(Work.Top + Work.Height - 16 - 48, single.Top);
    }
}
