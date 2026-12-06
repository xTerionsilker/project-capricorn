using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ProjectCapricorn.Services;

public interface ITrayIconService : IDisposable
{
    event Action? LeftClicked;
    event Action? RightClicked;
    event Action? BalloonClicked;
    /// <summary>Средний клик по иконке — мгновенный откат режима «Фокус».</summary>
    event Action? FocusPanicRequested;

    bool ShowBalloonNotification(string title, string message);
}

public class TrayIconService : ITrayIconService
{
    private const int WmApp = 0x8000;
    public const int WmTrayCallback = WmApp + 101;

    private const int NimAdd = 0x00000000;
    private const int NimModify = 0x00000001;
    private const int NimDelete = 0x00000002;

    private const int NifMessage = 0x00000001;
    private const int NifIcon = 0x00000002;
    private const int NifTip = 0x00000004;
    private const int NifInfo = 0x00000010;

    private const int NiifInfo = 0x00000001;
    private const int NiifUser = 0x00000004;
    private const int NiifLargeIcon = 0x00000020;

    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonUp = 0x0205;
    private const int WmMButtonUp = 0x0207;
    private const int NinBalloonUserClick = 0x0405;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpdata);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ExtractIconW(IntPtr hInst, string lpszExeFileName, int nIconIndex);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private IntPtr _hwnd;
    private IntPtr _hIcon;
    private bool _isCreated;
    private HwndSource? _hwndSource;

    public event Action? LeftClicked;
    public event Action? RightClicked;
    public event Action? BalloonClicked;
    public event Action? FocusPanicRequested;

    public bool ShowBalloonNotification(string title, string message)
    {
        if (!_isCreated || _hwnd == IntPtr.Zero) return false;

        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NifInfo,
            dwInfoFlags = _hIcon != IntPtr.Zero ? (NiifUser | NiifLargeIcon) : NiifInfo,
            hBalloonIcon = _hIcon,
            szInfoTitle = Truncate(title, 63),
            szInfo = Truncate(message, 255)
        };

        return Shell_NotifyIcon(NimModify, ref data);
    }

    private static string Truncate(string value, int maxLength) =>
        string.IsNullOrEmpty(value)
            ? string.Empty
            : (value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…");
    public void Initialize(Window window)
    {
        _hwnd = new WindowInteropHelper(window).EnsureHandle();
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);

        string exePath = Environment.ProcessPath ?? string.Empty;
        _hIcon = ExtractIconW(IntPtr.Zero, exePath, 0);

        var data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = WmTrayCallback,
            hIcon = _hIcon,
            szTip = $"Project Capricorn [ONLINE] {App.AppVersion}\nСредний клик — снять фокус"
        };

        _isCreated = Shell_NotifyIcon(NimAdd, ref data);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmTrayCallback)
        {
            int mouseMsg = lParam.ToInt32();
            if (mouseMsg == WmLButtonUp)
            {
                LeftClicked?.Invoke();
                handled = true;
            }
            else if (mouseMsg == WmRButtonUp)
            {
                RightClicked?.Invoke();
                handled = true;
            }
            else if (mouseMsg == WmMButtonUp)
            {
                FocusPanicRequested?.Invoke();
                handled = true;
            }
            else if (mouseMsg == NinBalloonUserClick)
            {
                BalloonClicked?.Invoke();
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_isCreated)
        {
            var data = new NOTIFYICONDATA
            {
                cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1
            };
            Shell_NotifyIcon(NimDelete, ref data);
            _isCreated = false;
        }

        if (_hwndSource != null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }

        if (_hIcon != IntPtr.Zero)
        {
            DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
        }

        GC.SuppressFinalize(this);
    }
}
