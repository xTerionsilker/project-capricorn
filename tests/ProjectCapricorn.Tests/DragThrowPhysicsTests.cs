using System;
using System.Diagnostics;
using System.Windows;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class DragThrowPhysicsTests
{
    [Fact]
    public void ComputeReleaseVelocity_SlowDragOrPause_ReturnsZero()
    {
        var physics = new DragThrowPhysics();
        long t0 = 1_000_000;
        long step = (long)(0.02 * Stopwatch.Frequency);
        physics.RecordDragDelta(1.0, 0.5, t0);
        physics.RecordDragDelta(1.0, 0.5, t0 + step);

        var (vx, vy) = physics.ComputeReleaseVelocity(t0 + step + (long)(0.01 * Stopwatch.Frequency));
        Assert.Equal(0.0, vx);
        Assert.Equal(0.0, vy);

        physics.Reset();
        physics.RecordDragDelta(40.0, 0.0, t0);
        physics.RecordDragDelta(40.0, 0.0, t0 + step);
        var paused = physics.ComputeReleaseVelocity(t0 + step + (long)(0.15 * Stopwatch.Frequency));
        Assert.Equal((0.0, 0.0), paused);
    }

    [Fact]
    public void StrongerThrow_ProducesHigherSpeedAndLongerGlide()
    {
        double slowLeft = 500, slowTop = 500, slowVx = 300, slowVy = 0;
        int slowFrames = 0;
        while (DragThrowPhysics.StepGlide(ref slowLeft, ref slowTop, ref slowVx, ref slowVy, 1.0 / 60.0))
        {
            slowFrames++;
        }

        double fastLeft = 500, fastTop = 500, fastVx = 1800, fastVy = 0;
        int fastFrames = 0;
        while (DragThrowPhysics.StepGlide(ref fastLeft, ref fastTop, ref fastVx, ref fastVy, 1.0 / 60.0))
        {
            fastFrames++;
        }

        Assert.True(fastFrames > slowFrames);
        Assert.True(fastLeft > slowLeft);
    }

    [Fact]
    public void IsApproachingEdge_OnlyTriggersWhenMovingTowardEdge()
    {
        var work = new Rect(0, 0, 1920, 1040);
        var nearLeft = new Rect(10, 400, 256, 256);

        Assert.True(DragThrowPhysics.IsApproachingEdge(nearLeft, work, vx: -200, vy: 0));
        Assert.False(DragThrowPhysics.IsApproachingEdge(nearLeft, work, vx: 200, vy: 0));

        var center = new Rect(800, 400, 256, 256);
        Assert.False(DragThrowPhysics.IsApproachingEdge(center, work, vx: 500, vy: 500));
    }

    [Fact]
    public void PickSafeRespawnPosition_StaysInsideWorkAreaWithPadding()
    {
        var work = new Rect(0, 0, 1920, 1040);
        var rand = new Random(42);
        var pos = DragThrowPhysics.PickSafeRespawnPosition(work, 336, 336, new Point(100, 500), rand);

        Assert.InRange(pos.X, 48.0, 1920.0 - 336.0 - 48.0);
        Assert.InRange(pos.Y, 48.0, 1040.0 - 336.0 - 48.0);
    }
}