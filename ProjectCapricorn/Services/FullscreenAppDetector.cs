using System.Runtime.InteropServices;
namespace ProjectCapricorn.Services;

/// <summary>
/// Определяет, активно ли сейчас стороннее полноэкранное приложение (например, игра),
/// чтобы автоматически приостанавливать тяжёлые оверлеи и эффекты.
/// </summary>
public static class FullscreenAppDetector
{
    private const uint MonitorDefaultToNearest = 2;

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

    public static bool IsFullscreenAppActive()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd) || IsIconic(hwnd))
        {
            return false;
        }

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == (uint)Environment.ProcessId)
        {
            return false;
        }

        char[] classBuf = t_classBuffer ??= new char[64];
        int classLen = GetClassName(hwnd, classBuf, classBuf.Length);
        if (classLen > 0 &&
            IgnoredShellClassesLookup.Contains(classBuf.AsSpan(0, classLen)))
        {
            return false;
        }

        if (!GetWindowRect(hwnd, out RECT winRect))
        {
            return false;
        }

        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero)
        {
            return false;
        }

        var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        return IsRectCoveringMonitor(
            winRect.Left, winRect.Top, winRect.Right, winRect.Bottom,
            monitorInfo.rcMonitor.Left, monitorInfo.rcMonitor.Top,
            monitorInfo.rcMonitor.Right, monitorInfo.rcMonitor.Bottom);
    }

    public static bool IsRectCoveringMonitor(
        int winLeft, int winTop, int winRight, int winBottom,
        int monLeft, int monTop, int monRight, int monBottom)
    {
        const int tolerancePx = 2;
        return winLeft <= monLeft + tolerancePx &&
               winTop <= monTop + tolerancePx &&
               winRight >= monRight - tolerancePx &&
               winBottom >= monBottom - tolerancePx &&
               (winRight - winLeft) > 0 &&
               (winBottom - winTop) > 0;
    }


    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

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
