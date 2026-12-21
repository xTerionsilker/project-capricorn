using System.Windows;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CapriPerchCalculatorTests
{
    private static bool TryWindow(Rect window, Rect work, double size, double padding,
        CapriPerchPose pose, double fraction, out Rect sprite)
    {
        bool ok = CapriPerchCalculator.TryCalculate(new(window, work, PerchEdge.Top, PerchSurfaceKind.Window),
            size, padding, pose, fraction, out var result);
        sprite = ok ? Rect.Inflate(result.Frame, -padding, -padding) : default;
        return ok;
    }

    private static readonly Rect Work = new(0, 0, 1920, 1040);

    [Fact]
    public void Poses_CoverSittingAndLyingSpritesOnly()
    {
        // Индексы спрайтов строго 1,2,4,5 (сидят 1/4, лежат 2/5); 3 и 6 — парящие, в посадку не идут.
        Assert.Equal(new[] { 0, 1, 3, 4 }, CapriPerchCalculator.Poses.Select(p => p.SpriteIndex).ToArray());
        // Опорные линии тел (не нижняя точка силуэта): таз у сидячих, торс у лежачих.
        Assert.Equal(new[] { 0.60, 0.76, 0.69, 0.74 }, CapriPerchCalculator.Poses.Select(p => p.ContactBottomFraction).ToArray());
        Assert.All(CapriPerchCalculator.Poses, pose =>
            Assert.InRange(pose.SpriteIndex, 0, MainWindow.CharacterSpriteUris.Length - 1));
    }

    [Fact]
    public void TryCalculate_WideWindowAwayFromEdges_SitsOnTopEdge()
    {
        var window = new Rect(400, 300, 1000, 600);
        foreach (var pose in CapriPerchCalculator.Poses)
        {
            Assert.True(TryWindow(window, Work, 256, 40, pose, 0.5, out var sprite));
            double expectedTop = window.Top - (pose.ContactBottomFraction * 256) + (256 * CapriPerchCalculator.SinkFraction);
            Assert.Equal(expectedTop, sprite.Top, precision: 6);
            Assert.True(sprite.Left >= window.Left);
            Assert.True(sprite.Right <= window.Right);
            Assert.True(sprite.Top >= Work.Top + 40);
        }
    }

    [Fact]
    public void TryCalculate_WindowTopTooCloseToWorkTop_ReturnsFalse()
    {
        // Гребень в 120 px от верха рабочей области: спрайт 256 сверху не помещается.
        var window = new Rect(400, 120, 1000, 600);
        foreach (var pose in CapriPerchCalculator.Poses)
        {
            Assert.False(TryWindow(window, Work, 256, 40, pose, 0.5, out _));
        }
    }

    [Fact]
    public void TryCalculate_WindowTooNarrowForPose_ReturnsFalse()
    {
        var window = new Rect(400, 300, 180, 600);
        foreach (var pose in CapriPerchCalculator.Poses)
        {
            Assert.False(TryWindow(window, Work, 256, 40, pose, 0.5, out _));
        }
    }

    [Fact]
    public void TryCalculate_PlacementFractionMovesAlongTopEdge()
    {
        var window = new Rect(400, 300, 1000, 600);
        var pose = CapriPerchCalculator.LieSprite2;

        Assert.True(TryWindow(window, Work, 256, 40, pose, 0.0, out var leftmost));
        Assert.True(TryWindow(window, Work, 256, 40, pose, 1.0, out var rightmost));

        double margin = Math.Max(8.0, 256 * 0.04);
        Assert.Equal(window.Left + margin - (pose.BoundsLeftFraction * 256), leftmost.Left, precision: 6);
        Assert.Equal(window.Right - margin - (pose.BoundsRightFraction * 256), rightmost.Left, precision: 6);
        Assert.True(rightmost.Left > leftmost.Left);
    }

    [Fact]
    public void TryCalculate_WindowExtendingBeyondWork_ClampsIntoWorkArea()
    {
        // Окно уехало за правый край монитора: посадка остаётся внутри рабочей области.
        var window = new Rect(1500, 300, 1000, 600);
        var pose = CapriPerchCalculator.SitSprite4;

        Assert.True(TryWindow(window, Work, 256, 40, pose, 1.0, out var sprite));
        Assert.True(sprite.Right <= Work.Right - 40);
        Assert.True(sprite.Left + (pose.BoundsLeftFraction * 256) >= window.Left);
    }

    [Fact]
    public void TryCalculate_WindowNearWorkBottom_ReturnsFalse()
    {
        var window = new Rect(400, 980, 1000, 40);
        Assert.False(TryWindow(window, Work, 256, 40, CapriPerchCalculator.LieSprite2, 0.5, out _));
    }

    [Fact]
    public void TryCalculate_InvalidInputs_ReturnFalse()
    {
        var window = new Rect(400, 300, 1000, 600);
        Assert.False(TryWindow(window, Work, 0, 40, CapriPerchCalculator.SitSprite1, 0.5, out _));
        Assert.False(TryWindow(new Rect(0, 0, 0, 0), Work, 256, 40, CapriPerchCalculator.SitSprite1, 0.5, out _));
    }
}
