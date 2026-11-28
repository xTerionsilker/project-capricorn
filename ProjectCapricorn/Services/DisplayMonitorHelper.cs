using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace ProjectCapricorn.Services;

public sealed record DisplayMonitorInfo(
    string DeviceName,
    string DisplayLabel,
    Rect BoundsDip,
    Rect WorkAreaDip,
    bool IsPrimary);

public static class DisplayMonitorHelper
{
    private const uint MonitorInfoFPrimary = 1;
    private const int MdtEffectiveDpi = 0;

    public static IReadOnlyList<DisplayMonitorInfo> GetMonitors()
    {
        var rawMonitors = new List<(MONITORINFOEX Info, uint DpiX, uint DpiY)>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr _, ref RECT _, IntPtr _) =>
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (!GetMonitorInfo(hMonitor, ref info)) return true;

            uint dpiX = 96, dpiY = 96;
            try
            {
                if (GetDpiForMonitor(hMonitor, MdtEffectiveDpi, out uint dx, out uint dy) == 0 && dx > 0 && dy > 0)
                {
                    dpiX = dx;
                    dpiY = dy;
                }
            }
            catch
            {
                // Fallback 96 DPI на старых версиях Windows
            }

            rawMonitors.Add((info, dpiX, dpiY));
            return true;
        }, IntPtr.Zero);

        var result = new List<DisplayMonitorInfo>(rawMonitors.Count);
        for (int i = 0; i < rawMonitors.Count; i++)
        {
            var (info, dpiX, dpiY) = rawMonitors[i];
            double scaleX = 96.0 / dpiX;
            double scaleY = 96.0 / dpiY;

            var bounds = ToDipRect(info.rcMonitor, scaleX, scaleY);
            var work = ToDipRect(info.rcWork, scaleX, scaleY);
            bool isPrimary = (info.dwFlags & MonitorInfoFPrimary) != 0;
            string primaryTag = isPrimary ? " [Основной]" : string.Empty;
            int pxW = info.rcMonitor.Right - info.rcMonitor.Left;
            int pxH = info.rcMonitor.Bottom - info.rcMonitor.Top;
            string label = $"Монитор {i + 1}{primaryTag} ({pxW}×{pxH})";

            result.Add(new DisplayMonitorInfo(info.szDevice, label, bounds, work, isPrimary));
        }

        return result;
    }

    public static DisplayMonitorInfo ResolveMonitor(string? savedDeviceName, IReadOnlyList<DisplayMonitorInfo>? monitors = null)
    {
        var list = monitors ?? GetMonitors();
        if (list.Count == 0)
        {
            var work = SystemParameters.WorkArea;
            return new DisplayMonitorInfo(string.Empty, "Монитор 1 [Основной]", work, work, true);
        }

        if (!string.IsNullOrWhiteSpace(savedDeviceName))
        {
            foreach (var m in list)
            {
                if (string.Equals(m.DeviceName, savedDeviceName, StringComparison.OrdinalIgnoreCase))
                    return m;
            }
        }

        foreach (var m in list)
        {
            if (m.IsPrimary) return m;
        }

        return list[0];
    }

    private static Rect ToDipRect(RECT r, double scaleX, double scaleY) =>
        new(r.Left * scaleX, r.Top * scaleY, (r.Right - r.Left) * scaleX, (r.Bottom - r.Top) * scaleY);

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX lpmi);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}
