using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ProjectCapricorn.Services;

public static class WindowClickThroughHelper
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    /// <summary>
    /// Вычисляет обновлённый Win32-стиль окна для скрытия из Alt+Tab/Win+Tab.
    /// </summary>
    internal static int ComputeHideFromTaskSwitcherExStyle(int exStyle, bool preventActivation = true)
    {
        int updated = exStyle | WsExToolWindow;
        return preventActivation ? (updated | WsExNoActivate) : (updated & ~WsExNoActivate);
    }

    /// <summary>
    /// Скрывает окно из переключателей Alt+Tab и Win+Tab и при необходимости предотвращает перехват фокуса.
    /// </summary>
    public static void HideFromTaskSwitcher(Window window, bool preventActivation = true)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        int exStyle = GetWindowLong(hwnd, GwlExStyle);
        int updated = ComputeHideFromTaskSwitcherExStyle(exStyle, preventActivation);
        if (updated != exStyle)
        {
            _ = SetWindowLong(hwnd, GwlExStyle, updated);
        }
    }

    /// <summary>
    /// Включает или выключает Win32-флаг WS_EX_TRANSPARENT на окне.
    /// </summary>
    public static void SetClickThrough(Window window, bool enabled)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;

        int exStyle = GetWindowLong(hwnd, GwlExStyle);
        int updated = enabled ? (exStyle | WsExTransparent) : (exStyle & ~WsExTransparent);
        if (updated != exStyle)
        {
            _ = SetWindowLong(hwnd, GwlExStyle, updated);
        }
    }

    public static void EnableClickThrough(Window window) => SetClickThrough(window, true);

    /// <summary>
    /// Отслеживает наведение курсора на click-through окно по экранным координатам,
    /// так как WS_EX_TRANSPARENT блокирует стандартные события MouseEnter/MouseLeave.
    /// Если указан interactiveElement, при наведении на него временно отключается click-through для кликов.
    /// </summary>
    public static void AttachHoverTracking(
        Window window,
        Action onHoverEnter,
        Action onHoverLeave,
        FrameworkElement? interactiveElement = null)
    {
        bool isHovered = false;
        bool isClickThrough = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };

        timer.Tick += (_, _) =>
        {
            if (!window.IsVisible) return;

            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;

            if (!GetWindowRect(hwnd, out RECT rect) || !GetCursorPos(out POINT pt)) return;

            bool hovered = pt.X >= rect.Left && pt.X < rect.Right && pt.Y >= rect.Top && pt.Y < rect.Bottom;
            if (hovered != isHovered)
            {
                isHovered = hovered;
                if (hovered) onHoverEnter();
                else onHoverLeave();
            }

            if (interactiveElement is not null)
            {
                bool overInteractive = hovered && IsPointInsideElement(pt, interactiveElement);
                bool wantClickThrough = !overInteractive;
                if (wantClickThrough != isClickThrough)
                {
                    isClickThrough = wantClickThrough;
                    SetClickThrough(window, isClickThrough);
                }
            }
        };

        window.IsVisibleChanged += (_, _) =>
        {
            if (window.IsVisible)
            {
                timer.Start();
            }
            else
            {
                timer.Stop();
                isHovered = false;
                if (!isClickThrough)
                {
                    isClickThrough = true;
                    SetClickThrough(window, true);
                }
            }
        };

        window.Closed += (_, _) => timer.Stop();

        if (window.IsVisible)
        {
            timer.Start();
        }
    }

    private static bool IsPointInsideElement(POINT pt, FrameworkElement element)
    {
        if (!element.IsVisible || element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return false;
        }

        Point topLeft = element.PointToScreen(new Point(0, 0));
        Point bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));
        return pt.X >= topLeft.X && pt.X < bottomRight.X && pt.Y >= topLeft.Y && pt.Y < bottomRight.Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
}
