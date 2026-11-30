using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public enum CapriPrankType
{
    MouseInversion = 0,
    DisableTaskManager = 1,
    ScreenFlip = 2,
    Winlocker = 3
}

public readonly record struct PrankTriggerResult(CapriPrankType Type, TimeSpan Duration);

public interface IPrankSystemAdapter
{
    bool IsMouseSwapped();
    bool SetMouseSwapped(bool swap);
    bool TryFlipScreen180(string? deviceName, out uint previousOrientation);
    bool TryRestoreScreenOrientation(string? deviceName, uint orientation);
    bool IsTaskManagerDisabled();
    bool TrySetTaskManagerDisabled(bool disabled);
}

public sealed class Win32PrankSystemAdapter : IPrankSystemAdapter
{
    private const int SmSwapButton = 23;
    private const int EnumCurrentSettings = -1;
    private const uint DmDisplayOrientation = 0x00000080;
    private const int DispChangeSuccessful = 0;

    private const string SystemPoliciesSubKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
    private const string DisableTaskMgrValueName = "DisableTaskMgr";

    public bool IsMouseSwapped() => GetSystemMetrics(SmSwapButton) != 0;

    public bool SetMouseSwapped(bool swap)
    {
        SwapMouseButton(swap);
        return IsMouseSwapped() == swap;
    }

    public bool TryFlipScreen180(string? deviceName, out uint previousOrientation)
    {
        previousOrientation = 0;
        var devMode = CreateDevMode();
        if (!EnumDisplaySettingsEx(deviceName, EnumCurrentSettings, ref devMode, 0))
            return false;

        previousOrientation = devMode.dmDisplayOrientation;
        devMode.dmFields |= DmDisplayOrientation;
        devMode.dmDisplayOrientation = (previousOrientation + 2) % 4;
        return ChangeDisplaySettingsEx(deviceName, ref devMode, IntPtr.Zero, 0, IntPtr.Zero) == DispChangeSuccessful;
    }

    public bool TryRestoreScreenOrientation(string? deviceName, uint orientation)
    {
        var devMode = CreateDevMode();
        if (!EnumDisplaySettingsEx(deviceName, EnumCurrentSettings, ref devMode, 0))
            return false;

        devMode.dmFields |= DmDisplayOrientation;
        devMode.dmDisplayOrientation = orientation;
        return ChangeDisplaySettingsEx(deviceName, ref devMode, IntPtr.Zero, 0, IntPtr.Zero) == DispChangeSuccessful;
    }

    public bool IsTaskManagerDisabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SystemPoliciesSubKey, writable: false);
            object? value = key?.GetValue(DisableTaskMgrValueName);
            return value is int intVal && intVal == 1;
        }
        catch
        {
            return false;
        }
    }

    public bool TrySetTaskManagerDisabled(bool disabled)
    {
        try
        {
            if (disabled)
            {
                using RegistryKey key = Registry.CurrentUser.CreateSubKey(SystemPoliciesSubKey, writable: true);
                key.SetValue(DisableTaskMgrValueName, 1, RegistryValueKind.DWord);
                return true;
            }

            using RegistryKey? existing = Registry.CurrentUser.OpenSubKey(SystemPoliciesSubKey, writable: true);
            existing?.DeleteValue(DisableTaskMgrValueName, throwOnMissingValue: false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static DEVMODE CreateDevMode() => new() { dmSize = (ushort)Marshal.SizeOf<DEVMODE>() };

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("user32.dll")]
    private static extern bool SwapMouseButton(bool fSwap);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsEx(
        string? lpszDeviceName, int iModeNum, ref DEVMODE lpDevMode, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(
        string? lpszDeviceName, ref DEVMODE lpDevMode, IntPtr hwnd, uint dwflags, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        private const int CchDeviceName = 32;
        private const int CchFormName = 32;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchDeviceName)]
        public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CchFormName)]
        public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }
}

public sealed class CapriPrankService : IDisposable
{
    public const int PrankTriggerChancePercent = 66;
    public const int ShortPrankMinSeconds = 5;
    public const int ShortPrankMaxSeconds = 13;
    public const int WinlockerPrankMinSeconds = 10;
    public const int WinlockerPrankMaxSeconds = 30;
    public const int TaskManagerPrankMinMinutes = 1;
    public const int TaskManagerPrankMaxMinutes = 10;

    private readonly IPrankSystemAdapter _adapter;
    private readonly Random _random;
    private readonly object _sync = new();

    private CancellationTokenSource? _mouseCts;
    private bool _mousePrankActive;
    private bool _originalMouseSwapped;

    private CancellationTokenSource? _screenCts;
    private bool _screenPrankActive;
    private string? _flippedDeviceName;
    private uint _originalOrientation;

    private CancellationTokenSource? _taskMgrCts;
    private bool _taskMgrPrankActive;

    private CancellationTokenSource? _winlockerCts;
    private bool _winlockerPrankActive;
    private bool _disposed;
    private Models.PrankOptions _options = new();

    public event Action<bool>? TaskManagerStateChanged;
    public event Action<string?, TimeSpan, string>? WinlockerRequested;
    public event Action? WinlockerCloseRequested;

    public CapriPrankService(IPrankSystemAdapter? adapter = null, Random? random = null)
    {
        _adapter = adapter ?? new Win32PrankSystemAdapter();
        _random = random ?? Random.Shared;
    }

    public bool ShouldTriggerPrank() => ShouldTriggerPrank(_random.Next(100));

    public static bool ShouldTriggerPrank(int rollZeroToNinetyNine) =>
        rollZeroToNinetyNine >= 0 && rollZeroToNinetyNine < PrankTriggerChancePercent;

    public bool IsTaskManagerDisabled() => _adapter.IsTaskManagerDisabled();

    public void SetOptions(Models.PrankOptions options)
    {
        bool shouldRestoreAll;
        lock (_sync)
        {
            _options = options;
            shouldRestoreAll = !options.Enabled;
        }

        if (shouldRestoreAll)
        {
            RestoreAll();
        }
    }

    public bool IsPrankEnabled(CapriPrankType prankType)
    {
        lock (_sync)
        {
            return IsPrankEnabledLocked(prankType);
        }
    }

    private bool IsPrankEnabledLocked(CapriPrankType prankType) =>
        _options.Enabled && prankType switch
        {
            CapriPrankType.MouseInversion => _options.MouseInversionEnabled,
            CapriPrankType.ScreenFlip => _options.ScreenFlipEnabled,
            CapriPrankType.DisableTaskManager => _options.DisableTaskManagerEnabled,
            CapriPrankType.Winlocker => _options.WinlockerEnabled,
            _ => false
        };

    public bool TryTriggerRandomPrank(string? monitorDeviceName, out PrankTriggerResult result)
    {
        result = default;
        List<CapriPrankType> candidates;
        lock (_sync)
        {
            if (_disposed || !_options.Enabled) return false;
            if (!ShouldTriggerPrank()) return false;
            candidates = GetAvailablePranksLocked();
            if (candidates.Count == 0) return false;
        }

        // Перемешиваем кандидатов, чтобы при неудаче системного вызова попробовать другой пранк.
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        foreach (CapriPrankType prank in candidates)
        {
            if (TryStartPrank(prank, monitorDeviceName, out result))
                return true;
        }

        return false;
    }

    public bool TryStartPrank(CapriPrankType prankType, string? monitorDeviceName, out PrankTriggerResult result)
    {
        result = default;
        if (!IsPrankEnabled(prankType)) return false;

        return prankType switch
        {
            CapriPrankType.MouseInversion => TryStartMouseInversion(out result),
            CapriPrankType.ScreenFlip => TryStartScreenFlip(monitorDeviceName, out result),
            CapriPrankType.DisableTaskManager => TryStartDisableTaskManager(out result),
            CapriPrankType.Winlocker => TryStartWinlocker(monitorDeviceName, out result),
            _ => false
        };
    }

    public bool EnableTaskManager()
    {
        CancellationTokenSource? oldCts;
        lock (_sync)
        {
            oldCts = _taskMgrCts;
            _taskMgrCts = null;
            _taskMgrPrankActive = false;
        }

        oldCts?.Cancel();
        oldCts?.Dispose();

        bool ok = _adapter.TrySetTaskManagerDisabled(false);
        TaskManagerStateChanged?.Invoke(_adapter.IsTaskManagerDisabled());
        return ok;
    }

    public void RestoreAll()
    {
        CancellationTokenSource? mouseCts;
        CancellationTokenSource? screenCts;
        CancellationTokenSource? taskMgrCts;
        CancellationTokenSource? winlockerCts;
        bool restoreMouse;
        bool originalMouseSwapped;
        bool restoreScreen;
        string? deviceName;
        uint originalOrientation;
        bool restoreTaskMgr;
        bool restoreWinlocker;

        lock (_sync)
        {
            mouseCts = _mouseCts;
            _mouseCts = null;
            restoreMouse = _mousePrankActive;
            originalMouseSwapped = _originalMouseSwapped;
            _mousePrankActive = false;

            screenCts = _screenCts;
            _screenCts = null;
            restoreScreen = _screenPrankActive;
            deviceName = _flippedDeviceName;
            originalOrientation = _originalOrientation;
            _screenPrankActive = false;

            taskMgrCts = _taskMgrCts;
            _taskMgrCts = null;
            restoreTaskMgr = _taskMgrPrankActive;
            _taskMgrPrankActive = false;

            winlockerCts = _winlockerCts;
            _winlockerCts = null;
            restoreWinlocker = _winlockerPrankActive;
            _winlockerPrankActive = false;
        }

        CancelAndDispose(mouseCts);
        CancelAndDispose(screenCts);
        CancelAndDispose(taskMgrCts);
        CancelAndDispose(winlockerCts);

        if (restoreMouse) _adapter.SetMouseSwapped(originalMouseSwapped);
        if (restoreScreen) _adapter.TryRestoreScreenOrientation(deviceName, originalOrientation);
        if (restoreTaskMgr)
        {
            _adapter.TrySetTaskManagerDisabled(false);
            TaskManagerStateChanged?.Invoke(_adapter.IsTaskManagerDisabled());
        }
        if (restoreWinlocker) WinlockerCloseRequested?.Invoke();
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }
        RestoreAll();
    }

    private List<CapriPrankType> GetAvailablePranksLocked()
    {
        if (!_options.Enabled) return [];
        var list = new List<CapriPrankType>(4);
        if (_options.MouseInversionEnabled && !_mousePrankActive) list.Add(CapriPrankType.MouseInversion);
        if (_options.ScreenFlipEnabled && !_screenPrankActive) list.Add(CapriPrankType.ScreenFlip);
        if (_options.DisableTaskManagerEnabled && !_taskMgrPrankActive && !_adapter.IsTaskManagerDisabled()) list.Add(CapriPrankType.DisableTaskManager);
        if (_options.WinlockerEnabled && !_winlockerPrankActive) list.Add(CapriPrankType.Winlocker);
        return list;
    }

    private bool TryStartMouseInversion(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _mousePrankActive) return false;
            bool wasSwapped = _adapter.IsMouseSwapped();
            if (!_adapter.SetMouseSwapped(!wasSwapped)) return false;

            _originalMouseSwapped = wasSwapped;
            _mousePrankActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(ShortPrankMinSeconds, ShortPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _mouseCts = cts;
            ScheduleRestore(duration, RestoreMouse, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.MouseInversion, duration);
            return true;
        }
    }

    private bool TryStartScreenFlip(string? monitorDeviceName, out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _screenPrankActive) return false;
            if (!_adapter.TryFlipScreen180(monitorDeviceName, out uint prevOrientation)) return false;

            _flippedDeviceName = monitorDeviceName;
            _originalOrientation = prevOrientation;
            _screenPrankActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(ShortPrankMinSeconds, ShortPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _screenCts = cts;
            ScheduleRestore(duration, RestoreScreen, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.ScreenFlip, duration);
            return true;
        }
    }

    private bool TryStartDisableTaskManager(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _taskMgrPrankActive || _adapter.IsTaskManagerDisabled()) return false;
            if (!_adapter.TrySetTaskManagerDisabled(true)) return false;

            _taskMgrPrankActive = true;
            TimeSpan duration = TimeSpan.FromMinutes(_random.Next(TaskManagerPrankMinMinutes, TaskManagerPrankMaxMinutes + 1));
            var cts = new CancellationTokenSource();
            _taskMgrCts = cts;
            ScheduleRestore(duration, () => EnableTaskManager(), cts.Token);
            result = new PrankTriggerResult(CapriPrankType.DisableTaskManager, duration);
        }

        TaskManagerStateChanged?.Invoke(_adapter.IsTaskManagerDisabled());
        return true;
    }

    private void RestoreMouse()
    {
        bool shouldRestore;
        bool original;
        lock (_sync)
        {
            shouldRestore = _mousePrankActive;
            original = _originalMouseSwapped;
            _mousePrankActive = false;
            _mouseCts?.Dispose();
            _mouseCts = null;
        }

        if (shouldRestore) _adapter.SetMouseSwapped(original);
    }

    private void RestoreScreen()
    {
        bool shouldRestore;
        string? deviceName;
        uint orientation;
        lock (_sync)
        {
            shouldRestore = _screenPrankActive;
            deviceName = _flippedDeviceName;
            orientation = _originalOrientation;
            _screenPrankActive = false;
            _screenCts?.Dispose();
            _screenCts = null;
        }

        if (shouldRestore) _adapter.TryRestoreScreenOrientation(deviceName, orientation);
    }

    private bool TryStartWinlocker(string? monitorDeviceName, out PrankTriggerResult result)
    {
        result = default;
        TimeSpan duration;
        string secretPassword;
        lock (_sync)
        {
            if (_disposed || _winlockerPrankActive) return false;

            _winlockerPrankActive = true;
            duration = TimeSpan.FromSeconds(_random.Next(WinlockerPrankMinSeconds, WinlockerPrankMaxSeconds + 1));
            secretPassword = GenerateUnknownPassword();
            var cts = new CancellationTokenSource();
            _winlockerCts = cts;
            ScheduleRestore(duration, RestoreWinlocker, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.Winlocker, duration);
        }

        WinlockerRequested?.Invoke(monitorDeviceName, duration, secretPassword);
        return true;
    }

    public void RestoreWinlocker()
    {
        CancellationTokenSource? cts;
        bool shouldClose;
        lock (_sync)
        {
            shouldClose = _winlockerPrankActive;
            _winlockerPrankActive = false;
            cts = _winlockerCts;
            _winlockerCts = null;
        }

        CancelAndDispose(cts);
        if (shouldClose) WinlockerCloseRequested?.Invoke();
    }

    private static string GenerateUnknownPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789!@#$%&*?";
        Span<char> buffer = stackalloc char[16];
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }
        return new string(buffer);
    }

    private static void ScheduleRestore(TimeSpan delay, Action restoreAction, CancellationToken token)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested)
                {
                    restoreAction();
                }
            }
            catch (OperationCanceledException)
            {
            }
        }, CancellationToken.None);
    }

    private static void CancelAndDispose(CancellationTokenSource? cts)
    {
        if (cts == null) return;
        try { cts.Cancel(); } catch { }
        cts.Dispose();
    }
}
