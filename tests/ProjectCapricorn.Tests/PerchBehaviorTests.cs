using System.Reflection;
using System.Windows;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class PerchBehaviorTests
{
    private static readonly ForegroundWindowPhysicalRect Bar = new(-1920, 1032, 0, 1080, -1920, 0, 0, 1080, 42, 4, 5);

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void ConvertsNegativeMonitorOriginOnce(double dpi)
    {
        Rect bounds = new(-1920 / dpi, 0, 1920 / dpi, 1080 / dpi);
        var monitor = new DisplayMonitorInfo("test", "", bounds, bounds, false, new Int32Rect(-1920, 0, 1920, 1080));
        Assert.True(PerchSurface.Matches(Bar, monitor));
        var surface = new PerchSurface(Bar, PerchSurfaceKind.Taskbar, PerchEdge.Top);
        var geometry = surface.Geometry(monitor);
        Assert.Equal(-1920 / dpi, geometry.Surface.Left, 6);
        Assert.Equal(1032 / dpi, geometry.Surface.Top, 6);
        Assert.False(surface.SameOwner(Bar with { ProcessId = 50 }));
        Assert.False(surface.SameOwner(Bar with { Monitor = 6 }));
        Assert.False(PerchSurface.Matches(Bar, monitor with { BoundsPx = new Int32Rect(0, 0, 1920, 1080) }));
    }

    [Theory]
    [InlineData(0, 1032, 1920, 1080, PerchEdge.Top, 0, 1032)]
    [InlineData(0, 0, 1920, 48, PerchEdge.Bottom, 180, 48)]
    [InlineData(0, 0, 48, 1080, PerchEdge.Right, 90, 48)]
    [InlineData(1872, 0, 1920, 1080, PerchEdge.Left, -90, 1872)]
    public void AllPosesContactInnerEdge(int x, int y, int right, int bottom, PerchEdge edge, int angle, int line)
    {
        var rect = Bar with { MonitorLeft = 0, MonitorRight = 1920, Left = x, Top = y, Right = right, Bottom = bottom };
        Assert.True(PerchSurface.TryTaskbarEdge(rect, out var actual));
        Assert.Equal(edge, actual);
        var geometry = new PerchSurfaceGeometry(new(x, y, right - x, bottom - y), new(0, 0, 1920, 1080),
            edge, PerchSurfaceKind.Taskbar);
        foreach (var pose in CapriPerchCalculator.Poses)
        foreach (double f in new[] { 0.0, 0.5, 1.0 })
        {
            Assert.True(CapriPerchCalculator.TryCalculate(geometry, 256, 40, pose, f, out var result));
            Assert.Equal(angle, result.Angle);
            Assert.Equal(line, result.ContactLine);
            double distance = 40 + Math.Max(256 * (pose.ContactBottomFraction - 0.035),
                256 * pose.VisibleBottomFraction - (48 - 15.12));
            var frame = result.Frame;
            double contact = edge switch
            {
                PerchEdge.Top => frame.Top + distance, PerchEdge.Bottom => frame.Bottom - distance,
                PerchEdge.Left => frame.Left + distance, _ => frame.Right - distance
            };
            Assert.Equal(line, contact, 6);
        }
    }

    [Fact]
    public void HiddenOrFloatingTaskbarRejected()
    {
        Assert.False(PerchSurface.TryTaskbarEdge(Bar with { Top = 1078 }, out _));
        Assert.False(PerchSurface.TryTaskbarEdge(Bar with { Bottom = 1100 }, out _));
        Assert.False(PerchSurface.TryTaskbarEdge(Bar with { Bottom = 1070 }, out _));
    }

    [Fact]
    public void PauseAndRepeatedSlipPreserveBudget()
    {
        var behavior = new PerchBehaviorController(new Random(5));
        behavior.Land(0);
        behavior.Slip(PerchSlipReason.Dragged, 1);
        for (int i = 1; i <= 3; i++)
        {
            long due = behavior.Due;
            behavior.Slip(PerchSlipReason.Silent, due - 30);
            behavior.Suspend(true, due - 20);
            behavior.Suspend(true, due - 10);
            Assert.False(behavior.BeginReturn(due));
            behavior.Suspend(false, due);
            Assert.False(behavior.BeginReturn(due + 19));
            Assert.True(behavior.BeginReturn(due + 20));
            Assert.Equal(i, behavior.Attempts);
            behavior.Slip(PerchSlipReason.Silent, due + 21);
        }
        Assert.Equal(PerchState.Free, behavior.State);
        Assert.False(behavior.BeginReturn(long.MaxValue));
    }

    [Fact]
    public void ShiftExcludesCurrentPose()
    {
        var behavior = new PerchBehaviorController(new Random(2));
        behavior.Rest(100);
        Assert.InRange(behavior.Due, 25100L, 55100L);
        var candidates = behavior.Candidates(CapriPerchCalculator.SitSprite1).ToArray();
        Assert.Equal(3, candidates.Distinct().Count());
        Assert.DoesNotContain(CapriPerchCalculator.SitSprite1, candidates);
        behavior.Land(behavior.Due, true);
        Assert.Equal(PerchState.TransitioningPose, behavior.State);
    }

    [Theory]
    [InlineData(nameof(CapriPhrases.PerchDraggedOff))]
    [InlineData(nameof(CapriPhrases.PerchEdgeSlip))]
    [InlineData(nameof(CapriPhrases.PerchReturn))]
    public void PerchLinesAreDistinct(string name)
    {
        var pool = (string[])typeof(CapriPhrases).GetField(name + "Variants", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        Assert.Equal(10, pool.Length);
        Assert.Equal(10, pool.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Count());
        var property = typeof(CapriPhrases).GetProperty(name)!;
        object? last = null;
        for (int i = 0; i < 100; i++)
        {
            var next = property.GetValue(null);
            Assert.NotEqual(last, next);
            last = next;
        }
    }
}
