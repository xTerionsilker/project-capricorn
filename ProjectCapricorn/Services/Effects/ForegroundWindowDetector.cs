using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace ProjectCapricorn.Services;

// Прямоугольник окна в физических пикселях + границы его монитора (для проверки
// «полноэкранности» и слежения за окном после посадки Капри на его верх).
public readonly record struct ForegroundWindowPhysicalRect(
    int Left, int Top, int Right, int Bottom,
    int MonitorLeft, int MonitorTop, int MonitorRight, int MonitorBottom,
    uint ProcessId, IntPtr Handle, nint Monitor);

// Лёгкий снимок окна для кадрового слежения: без мониторных запросов.
public readonly record struct WindowPhysicalRect(
    int Left, int Top, int Right, int Bottom, uint ProcessId);

public static class ForegroundWindowDetector
{
    private const uint MonitorDefaultToNearest = 2;
    private const uint GwHwndNext = 2;

    private static readonly HashSet<string> IgnoredShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd"
    };

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> IgnoredShellClassesLookup =
        IgnoredShellClasses.GetAlternateLookup<ReadOnlySpan<char>>();

    [ThreadStatic]
    private static char[]? t_classBuffer;

    // Окно, на которое можно садиться: активное (foreground) и не полноэкранное.
    // Если foreground — само окно Капри (активация при появлении), берём следующее
    // подходящее окно в Z-порядке — то, что было активным до неё.
    public static bool TryGetForegroundWindowRect(out ForegroundWindowPhysicalRect rect)
    {
        IntPtr foreground = GetForegroundWindow();
        if (foreground == IntPtr.Zero) return Fail(out rect);

        if (IsPerchCandidate(foreground, out uint foregroundPid) && foregroundPid != (uint)Environment.ProcessId)
        {
            return TryGetWindowRect(foreground, out rect);
        }

        if (!IsWindowVisible(foreground) || GetWindowThreadProcessId(foreground, out uint ownPid) == 0
            || ownPid != (uint)Environment.ProcessId)
        {
            return Fail(out rect);
        }

        // Foreground — Капри: спускаемся по Z-порядку до первого чужого окна.
        IntPtr? current = GetTopWindow(IntPtr.Zero);
        for (int hops = 0; current is { } hwnd && hwnd != IntPtr.Zero && hops < 200; hops++)
        {
            if (hwnd != foreground && IsPerchCandidate(hwnd, out uint pid) && pid != (uint)Environment.ProcessId)
            {
                return TryGetWindowRect(hwnd, out rect);
            }

            IntPtr next = GetWindow(hwnd, GwHwndNext);
            if (next == IntPtr.Zero || next == hwnd) break;
            current = next;
        }

        return Fail(out rect);
    }

    public static bool TryGetWindowRect(IntPtr hwnd, out ForegroundWindowPhysicalRect rect)
    {
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return Fail(out rect);
        if (!GetWindowRect(hwnd, out RECT winRect)) return Fail(out rect);

        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return Fail(out rect);

        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo)) return Fail(out rect);

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        rect = new ForegroundWindowPhysicalRect(
            winRect.Left, winRect.Top, winRect.Right, winRect.Bottom,
            monitorInfo.rcMonitor.Left, monitorInfo.rcMonitor.Top,
            monitorInfo.rcMonitor.Right, monitorInfo.rcMonitor.Bottom, pid, hwnd, monitor);
        return true;
    }

    public static bool TryGetWindowPhysicalRect(IntPtr hwnd, out WindowPhysicalRect rect)
    {
        rect = default;
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
        if (!GetWindowRect(hwnd, out RECT winRect)) return false;
        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        rect = new WindowPhysicalRect(winRect.Left, winRect.Top, winRect.Right, winRect.Bottom, pid);
        return true;
    }

    public static bool IsOnMonitor(nint hwnd, nint monitor) =>
        MonitorFromWindow(hwnd, 0) == monitor;

    public static bool IsWindowAlive(IntPtr hwnd, uint expectedPid)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        return GetWindowThreadProcessId(hwnd, out uint pid) != 0 && pid == expectedPid;
    }

    public static bool IsCoveringMonitor(ForegroundWindowPhysicalRect rect) =>
        FullscreenAppDetector.IsRectCoveringMonitor(
            rect.Left, rect.Top, rect.Right, rect.Bottom,
            rect.MonitorLeft, rect.MonitorTop, rect.MonitorRight, rect.MonitorBottom);


    public static bool TryGetTaskbar(DisplayMonitorInfo monitor, out PerchSurface surface)
    {
        surface = default;
        string name = monitor.IsPrimary ? "Shell_TrayWnd" : "Shell_SecondaryTrayWnd";
        nint hwnd = 0;
        for (int i = 0; i < 64; i++)
        {
            hwnd = FindWindowEx(0, hwnd, name, null);
            if (hwnd == 0) break;
            if (TryGetWindowRect(hwnd, out var rect) && TryReadTaskbar(rect, monitor, out surface)) return true;
        }
        return false;
    }

    public static bool TryReadTaskbar(ForegroundWindowPhysicalRect rect, DisplayMonitorInfo monitor,
        out PerchSurface surface)
    {
        surface = default;
        if (!PerchSurface.Matches(rect, monitor) || !PerchSurface.TryTaskbarEdge(rect, out var edge)) return false;

        // ABM_GETTASKBARPOS описывает только системную панель. Для вторичных
        // панелей Explorer источником геометрии служит их собственный HWND.
        var data = new AppBarData { Size = (uint)Marshal.SizeOf<AppBarData>(), Window = rect.Handle };
        if (monitor.IsPrimary)
        {
            if (SHAppBarMessage(AbmGetTaskbarPos, ref data) == 0
                || data.Edge != AppBarSide(edge)
                || data.Bounds.Left != rect.Left || data.Bounds.Right != rect.Right
                || data.Bounds.Top != rect.Top || data.Bounds.Bottom != rect.Bottom) return false;
        }
        data.Edge = AppBarSide(edge);
        data.Bounds = new RECT { Left = rect.MonitorLeft, Top = rect.MonitorTop,
            Right = rect.MonitorRight, Bottom = rect.MonitorBottom };
        nint autoHide = SHAppBarMessage(AbmGetAutoHideBarEx, ref data);
        if (autoHide != 0 && autoHide != rect.Handle) return false;
        surface = new(rect, PerchSurfaceKind.Taskbar, edge);
        return true;
    }

    private static uint AppBarSide(PerchEdge edge) => edge switch
    {
        PerchEdge.Right => 0, PerchEdge.Bottom => 1, PerchEdge.Left => 2, _ => 3
    };

    private const uint AbmGetTaskbarPos = 5, AbmGetAutoHideBarEx = 11;

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint Size;
        public nint Window;
        public uint Callback, Edge;
        public RECT Bounds;
        public nint Param;
    }

    [DllImport("shell32.dll")]
    private static extern nint SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string className, string? title);

    private static bool Fail(out ForegroundWindowPhysicalRect rect)
    {
        rect = default;
        return false;
    }

    // Видимое, не свёрнутое, не своё, не оболочка (рабочий стол/Desktop-трей).
    private static bool IsPerchCandidate(IntPtr hwnd, out uint pid)
    {
        pid = 0;
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return false;
        if (GetWindowThreadProcessId(hwnd, out pid) == 0 || pid == 0) return false;

        char[] classBuf = t_classBuffer ??= new char[64];
        int classLen = GetClassName(hwnd, classBuf, classBuf.Length);
        return classLen == 0 || !IgnoredShellClassesLookup.Contains(classBuf.AsSpan(0, classLen));
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetTopWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, [Out] char[] lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }
}
