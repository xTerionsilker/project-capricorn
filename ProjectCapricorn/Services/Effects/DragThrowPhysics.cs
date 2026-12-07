using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;

namespace ProjectCapricorn.Services;

public sealed class DragThrowPhysics
{
    public const double MinThrowSpeed = 140.0;
    public const double MaxThrowSpeed = 4200.0;
    public const double DefaultFriction = 3.2;
    public const double DefaultStopSpeed = 25.0;
    public const double DefaultEdgeMargin = 16.0;

    private const double SampleWindowSeconds = 0.10;
    private const double ReleasePauseThresholdSeconds = 0.08;

    private readonly record struct DragSample(double Dx, double Dy, long TimestampTicks);

    private readonly List<DragSample> _samples = new(16);

    public void Reset() => _samples.Clear();

    public void RecordDragDelta(double dx, double dy, long timestampTicks)
    {
        _samples.Add(new DragSample(dx, dy, timestampTicks));
        PruneOldSamples(timestampTicks);
    }

    public (double Vx, double Vy) ComputeReleaseVelocity(long nowTicks)
    {
        PruneOldSamples(nowTicks);
        if (_samples.Count == 0) return (0.0, 0.0);

        long lastTicks = _samples[^1].TimestampTicks;
        double sinceLast = (nowTicks - lastTicks) / (double)Stopwatch.Frequency;
        if (sinceLast > ReleasePauseThresholdSeconds)
        {
            return (0.0, 0.0);
        }

        double totalDx = 0.0;
        double totalDy = 0.0;
        for (int i = 0; i < _samples.Count; i++)
        {
            totalDx += _samples[i].Dx;
            totalDy += _samples[i].Dy;
        }

        double windowSeconds = Math.Max(0.016, (nowTicks - _samples[0].TimestampTicks) / (double)Stopwatch.Frequency);
        double vx = totalDx / windowSeconds;
        double vy = totalDy / windowSeconds;
        double speed = Math.Sqrt((vx * vx) + (vy * vy));

        if (speed < MinThrowSpeed) return (0.0, 0.0);

        if (speed > MaxThrowSpeed)
        {
            double factor = MaxThrowSpeed / speed;
            vx *= factor;
            vy *= factor;
        }

        return (vx, vy);
    }


    private void PruneOldSamples(long nowTicks)
    {
        long maxAgeTicks = (long)(SampleWindowSeconds * Stopwatch.Frequency);
        while (_samples.Count > 0 && (nowTicks - _samples[0].TimestampTicks) > maxAgeTicks)
        {
            _samples.RemoveAt(0);
        }
    }

    public static bool StepGlide(
        ref double left,
        ref double top,
        ref double vx,
        ref double vy,
        double dtSeconds,
        double frictionPerSecond = DefaultFriction,
        double stopSpeed = DefaultStopSpeed)
    {
        if (dtSeconds <= 0)
        {
            return Math.Sqrt((vx * vx) + (vy * vy)) >= stopSpeed;
        }

        left += vx * dtSeconds;
        top += vy * dtSeconds;

        double decay = Math.Exp(-frictionPerSecond * dtSeconds);
        vx *= decay;
        vy *= decay;

        return Math.Sqrt((vx * vx) + (vy * vy)) >= stopSpeed;
    }

    public static bool IsApproachingEdge(
        Rect charBounds,
        Rect workArea,
        double vx,
        double vy,
        double margin = DefaultEdgeMargin)
    {
        return (charBounds.Left <= workArea.Left + margin && vx < 0)
            || (charBounds.Right >= workArea.Right - margin && vx > 0)
            || (charBounds.Top <= workArea.Top + margin && vy < 0)
            || (charBounds.Bottom >= workArea.Bottom - margin && vy > 0);
    }

    public static Point PickSafeRespawnPosition(
        Rect workArea,
        double totalWidth,
        double totalHeight,
        Point currentCenter,
        Random rand,
        double edgePadding = 48.0)
    {
        double minX = workArea.Left + edgePadding;
        double maxX = Math.Max(minX, workArea.Right - totalWidth - edgePadding);
        double minY = workArea.Top + edgePadding;
        double maxY = Math.Max(minY, workArea.Bottom - totalHeight - edgePadding);

        Point best = new(minX, minY);
        double bestDistSq = -1.0;

        for (int i = 0; i < 6; i++)
        {
            double x = minX + (rand.NextDouble() * (maxX - minX));
            double y = minY + (rand.NextDouble() * (maxY - minY));
            double cx = x + (totalWidth / 2.0);
            double cy = y + (totalHeight / 2.0);
            double dx = cx - currentCenter.X;
            double dy = cy - currentCenter.Y;
            double distSq = (dx * dx) + (dy * dy);
            if (distSq > bestDistSq)
            {
                bestDistSq = distSq;
                best = new Point(x, y);
            }
        }

        return best;
    }
}