using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IGlobalHotkeyService : IDisposable
{
    event Action<SettingKeybind>? HotkeyPressed;
    IReadOnlyCollection<Guid> FailedBindIds { get; }
    IReadOnlyCollection<Guid> SyncHotkeys(IReadOnlyList<SettingKeybind> keybinds);
}

public sealed class GlobalHotkeyService : IGlobalHotkeyService
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    private readonly Dictionary<int, SettingKeybind> _registered = new();
    private readonly Func<IntPtr, int, uint, uint, bool> _registerHotKey;
    private readonly Func<IntPtr, int, bool> _unregisterHotKey;
    private HwndSource? _hwndSource;
    private IReadOnlyList<SettingKeybind>? _pendingKeybinds;
    private int _nextId = 0x5000;
    private bool _disposed;

    public GlobalHotkeyService(
        Func<IntPtr, int, uint, uint, bool>? registerHotKey = null,
        Func<IntPtr, int, bool>? unregisterHotKey = null)
    {
        _registerHotKey = registerHotKey ?? ((handle, id, modifiers, vk) => RegisterHotKey(handle, id, modifiers, vk));
        _unregisterHotKey = unregisterHotKey ?? ((handle, id) => UnregisterHotKey(handle, id));
    }

    public event Action<SettingKeybind>? HotkeyPressed;
    public IReadOnlyCollection<Guid> FailedBindIds => _failedBindIds;
    private readonly HashSet<Guid> _failedBindIds = [];

    public void Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (_disposed || _hwndSource != null) return;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        _hwndSource = HwndSource.FromHwnd(handle);
        if (_hwndSource == null) return;

        _hwndSource.AddHook(WndProc);
        if (_pendingKeybinds is not null)
        {
            SyncHotkeys(_pendingKeybinds);
        }
    }

    public IReadOnlyCollection<Guid> SyncHotkeys(IReadOnlyList<SettingKeybind> keybinds)
    {
        _failedBindIds.Clear();
        UnregisterAll();
        if (_disposed) return _failedBindIds;

        _pendingKeybinds = keybinds is null ? null : [.. keybinds];
        if (_hwndSource == null || keybinds is null) return _failedBindIds;

        IntPtr handle = _hwndSource.Handle;
        foreach (var bind in keybinds)
        {
            if (!TryConvertToWin32(bind.Modifiers, bind.Key, out uint fsModifiers, out uint vk))
            {
                _failedBindIds.Add(bind.Id);
                continue;
            }

            int id = _nextId++;
            if (_registerHotKey(handle, id, fsModifiers | ModNoRepeat, vk))
            {
                _registered[id] = bind;
            }
            else
            {
                _failedBindIds.Add(bind.Id);
            }
        }

        return _failedBindIds;
    }

    public static bool TryConvertToWin32(ModifierKeys modifiers, Key key, out uint fsModifiers, out uint virtualKey)
    {
        fsModifiers = 0;
        virtualKey = 0;

        if (key == Key.None || IsModifierOnlyKey(key)) return false;

        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk <= 0) return false;

        if (modifiers.HasFlag(ModifierKeys.Alt)) fsModifiers |= ModAlt;
        if (modifiers.HasFlag(ModifierKeys.Control)) fsModifiers |= ModControl;
        if (modifiers.HasFlag(ModifierKeys.Shift)) fsModifiers |= ModShift;
        if (modifiers.HasFlag(ModifierKeys.Windows)) fsModifiers |= ModWin;

        virtualKey = (uint)vk;
        return true;
    }

    public static bool IsModifierOnlyKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or
        Key.LWin or Key.RWin or
        Key.System;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered.TryGetValue(wParam.ToInt32(), out var bind))
        {
            handled = true;
            HotkeyPressed?.Invoke(bind);
        }
        return IntPtr.Zero;
    }

    private void UnregisterAll()
    {
        if (_hwndSource == null)
        {
            _registered.Clear();
            return;
        }

        IntPtr handle = _hwndSource.Handle;
        foreach (int id in _registered.Keys)
        {
            _unregisterHotKey(handle, id);
        }
        _registered.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAll();
        _pendingKeybinds = null;
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
