using System.Windows;

namespace ProjectCapricorn.Services;

public readonly record struct PerchSurface(ForegroundWindowPhysicalRect Physical, PerchSurfaceKind Kind, PerchEdge Edge)
{
    public static bool Matches(ForegroundWindowPhysicalRect r, DisplayMonitorInfo monitor) =>
        monitor.BoundsPx is { Width: > 0, Height: > 0 } b && r.MonitorLeft == b.X && r.MonitorTop == b.Y
        && r.MonitorRight == b.X + b.Width && r.MonitorBottom == b.Y + b.Height
        && r.Right > r.Left && r.Bottom > r.Top && r.ProcessId != 0 && r.Handle != 0 && r.Monitor != 0;

    public bool SameOwner(ForegroundWindowPhysicalRect other) =>
        Physical.Handle == other.Handle && Physical.ProcessId == other.ProcessId && Physical.Monitor == other.Monitor;

    public PerchSurfaceGeometry Geometry(DisplayMonitorInfo monitor)
    {
        var r = Physical;
        var bounds = monitor.BoundsDip;
        double sx = bounds.Width / (r.MonitorRight - r.MonitorLeft);
        double sy = bounds.Height / (r.MonitorBottom - r.MonitorTop);
        var dip = new Rect(bounds.Left + (r.Left - r.MonitorLeft) * sx, bounds.Top + (r.Top - r.MonitorTop) * sy,
            (r.Right - r.Left) * sx, (r.Bottom - r.Top) * sy);
        return new(dip, monitor.WorkAreaDip, Edge, Kind);
    }

    public static bool TryTaskbarEdge(ForegroundWindowPhysicalRect r, out PerchEdge edge)
    {
        edge = default;
        // Выезжающая или спрятанная панель обрезана границей монитора.
        if (r.Left < r.MonitorLeft || r.Top < r.MonitorTop || r.Right > r.MonitorRight
            || r.Bottom > r.MonitorBottom || Math.Min(r.Right - r.Left, r.Bottom - r.Top) < 12) return false;
        if (r.Left == r.MonitorLeft && r.Right == r.MonitorRight && (r.Top == r.MonitorTop ^ r.Bottom == r.MonitorBottom))
            edge = r.Top == r.MonitorTop ? PerchEdge.Bottom : PerchEdge.Top;
        else if (r.Top == r.MonitorTop && r.Bottom == r.MonitorBottom && (r.Left == r.MonitorLeft ^ r.Right == r.MonitorRight))
            edge = r.Left == r.MonitorLeft ? PerchEdge.Right : PerchEdge.Left;
        else return false;
        return true;
    }
}
