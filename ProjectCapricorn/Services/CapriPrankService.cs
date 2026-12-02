using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

public enum CapriPrankType
{
    MouseInversion = 0,
    DisableTaskManager = 1,
    ScreenFlip = 2,
    Winlocker = 3,
    KeyboardLock = 4,
    CrashSpotify = 5,
    CrashSteam = 6,
    DisconnectInternet = 7,
    MuteSound = 8,
    CrashDiscord = 9,
    CrashBrowser = 10,
    FakeSystemErrors = 11,
    MouseLock = 12,
    BrowserSearch = 13,
    KeyboardLayoutSwap = 14
}

public readonly record struct KeyboardLayoutEntry(IntPtr Handle, string Klid);

public sealed record KeyboardLayoutBackup(
    IReadOnlyList<KeyboardLayoutEntry> OriginalLayouts,
    IntPtr OriginalActiveHandle,
    IReadOnlyList<IntPtr> TemporaryHandles);

public readonly record struct PrankTriggerResult(CapriPrankType Type, TimeSpan Duration);

public interface IPrankSystemAdapter
{
    bool IsMouseSwapped();
    bool SetMouseSwapped(bool swap);
    bool TryFlipScreen180(string? deviceName, out uint previousOrientation);
    bool TryRestoreScreenOrientation(string? deviceName, uint orientation);
    bool IsTaskManagerDisabled();
    bool TrySetTaskManagerDisabled(bool disabled);
    bool TrySetKeyboardLocked(bool locked);
    bool TrySetMouseLocked(bool locked);
    bool TryCrashProcesses(IReadOnlyList<string> processNames);
    bool TryDisconnectInternet(out IReadOnlyList<string> disabledAdapters);
    void RestoreInternet(IReadOnlyList<string> disabledAdapters);
    bool IsAudioMuted();
    bool TrySetAudioMuted(bool muted);
    bool TryShowFakeSystemErrors(IReadOnlyList<(string Title, string Message)> errors);
    void CloseFakeSystemErrors();
    bool TryOpenBrowserUrl(string url);
    bool TrySwapKeyboardLayouts(out KeyboardLayoutBackup? backup);
    void RestoreKeyboardLayouts(KeyboardLayoutBackup backup);
}

public sealed partial class Win32PrankSystemAdapter : IPrankSystemAdapter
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

public interface ICapriPrankService : IDisposable
{
    event Action<bool>? TaskManagerStateChanged;
    event Action<string?, string>? WinlockerRequested;
    event Action? WinlockerCloseRequested;

    bool IsTaskManagerDisabled();
    void SetOptions(Models.PrankOptions options);
    bool TryTriggerRandomPrank(string? monitorDeviceName, out PrankTriggerResult result);
    bool TryStartPrank(CapriPrankType prankType, string? monitorDeviceName, out PrankTriggerResult result);
    bool EnableTaskManager();
    void RestoreAll();
    void RestoreWinlocker();
}

public sealed class CapriPrankService : ICapriPrankService
{
    public const int PrankTriggerChancePercent = 66;
    public const int ShortPrankMinSeconds = 5;
    public const int ShortPrankMaxSeconds = 13;
    public const int KeyboardLockMinSeconds = 7;
    public const int KeyboardLockMaxSeconds = 11;
    public const int MediumPrankMinSeconds = 3;
    public const int MediumPrankMaxSeconds = 17;
    public const int KeyboardLayoutPrankMinSeconds = 11;
    public const int KeyboardLayoutPrankMaxSeconds = 37;
    public const int TaskManagerPrankMinMinutes = 1;
    public const int TaskManagerPrankMaxMinutes = 10;

    private static readonly string[] SpotifyProcessNames = ["Spotify"];
    private static readonly string[] SteamProcessNames = ["steam", "steamwebhelper"];
    private static readonly string[] DiscordProcessNames = ["Discord", "DiscordPTB", "DiscordCanary"];
    private static readonly string[] BrowserProcessNames =
        ["chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "browser", "Arc"];

    private static readonly string[] CapriBrowserSearchQueries =
    [
        "почему Капри такая умная",
        "как подружиться с ИИ на рабочем столе",
        "что делать если Капри захватила мой ПК",
        "как задобрить Капри шоколадкой",
        "Project Capricorn скачать бесплатно без смс",
        "почему мышка сама двигается помощь",
        "признаки того что голосовой помощник следит за тобой",
        "сколько оперативки нужно для счастья Капри"
    ];

    private static readonly (string Title, string Message)[] FakeErrorTemplates =
    [
        ("Критическая ошибка системы — ntoskrnl.exe",
         "Обнаружено критическое повреждение ядра Windows (0xC000021A).\nСистемный том C:\\ переведён в режим экстренной блокировки для предотвращения потери данных.\nКод остановки: CRITICAL_PROCESS_DIED"),
        ("lsass.exe — Ошибка приложения",
         "Инструкция по адресу 0x00007FF8A41B009C обратилась к памяти по адресу 0x0000000000000000. Память не может быть \"read\".\nСбой подсистемы безопасности. Немедленно сохраните данные."),
        ("Windows Security — Критическая угроза",
         "Обнаружен несанкционированный доступ к памяти ядра (Ring-0).\nДрайвер: capricorn_sys.sys\nСтатус: ВЫПОЛНЯЕТСЯ ЭКСТРЕННЫЙ ДАМП ПАМЯТИ"),
        ("svchost.exe — Сбой службы RPC",
         "Системный процесс \"Удаленный вызов процедур (RPC)\" неожиданно завершился с кодом 0x800706BA.\nСистема будет принудительно перезагружена через 60 секунд."),
        ("explorer.exe — Фатальная ошибка",
         "Повреждена таблица разделов NTFS на диске C:\\.\nНе выключайте компьютер. Обратитесь к системному администратору.")
    ];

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

    private CancellationTokenSource? _keyboardLockCts;
    private bool _keyboardLockActive;

    private CancellationTokenSource? _mouseLockCts;
    private bool _mouseLockActive;

    private CancellationTokenSource? _internetCts;
    private bool _internetPrankActive;
    private IReadOnlyList<string>? _disabledAdapters;

    private CancellationTokenSource? _muteCts;
    private bool _mutePrankActive;
    private bool _originalAudioMuted;

    private CancellationTokenSource? _keyboardLayoutCts;
    private bool _keyboardLayoutPrankActive;
    private KeyboardLayoutBackup? _keyboardLayoutBackup;

    private bool _winlockerPrankActive;
    private bool _disposed;
    private Models.PrankOptions _options = new();

    public event Action<bool>? TaskManagerStateChanged;
    public event Action<string?, string>? WinlockerRequested;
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
            CapriPrankType.KeyboardLock => _options.KeyboardLockEnabled,
            CapriPrankType.CrashSpotify => _options.CrashSpotifyEnabled,
            CapriPrankType.CrashSteam => _options.CrashSteamEnabled,
            CapriPrankType.DisconnectInternet => _options.DisconnectInternetEnabled,
            CapriPrankType.MuteSound => _options.MuteSoundEnabled,
            CapriPrankType.CrashDiscord => _options.CrashDiscordEnabled,
            CapriPrankType.CrashBrowser => _options.CrashBrowserEnabled,
            CapriPrankType.FakeSystemErrors => _options.FakeSystemErrorsEnabled,
            CapriPrankType.MouseLock => _options.MouseLockEnabled,
            CapriPrankType.BrowserSearch => _options.BrowserSearchEnabled,
            CapriPrankType.KeyboardLayoutSwap => _options.KeyboardLayoutEnabled,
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
            CapriPrankType.KeyboardLock => TryStartKeyboardLock(out result),
            CapriPrankType.CrashSpotify => TryStartCrashApp(CapriPrankType.CrashSpotify, SpotifyProcessNames, out result),
            CapriPrankType.CrashSteam => TryStartCrashApp(CapriPrankType.CrashSteam, SteamProcessNames, out result),
            CapriPrankType.DisconnectInternet => TryStartDisconnectInternet(out result),
            CapriPrankType.MuteSound => TryStartMuteSound(out result),
            CapriPrankType.CrashDiscord => TryStartCrashApp(CapriPrankType.CrashDiscord, DiscordProcessNames, out result),
            CapriPrankType.CrashBrowser => TryStartCrashApp(CapriPrankType.CrashBrowser, BrowserProcessNames, out result),
            CapriPrankType.FakeSystemErrors => TryStartFakeSystemErrors(out result),
            CapriPrankType.MouseLock => TryStartMouseLock(out result),
            CapriPrankType.BrowserSearch => TryStartBrowserSearch(out result),
            CapriPrankType.KeyboardLayoutSwap => TryStartKeyboardLayoutSwap(out result),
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
        CancellationTokenSource? mouseCts, screenCts, taskMgrCts, keyboardCts, mouseLockCts, internetCts, muteCts, keyboardLayoutCts;
        bool restoreMouse, originalMouseSwapped, restoreScreen, restoreTaskMgr, restoreWinlocker;
        bool restoreKeyboard, restoreMouseLock, restoreInternet, restoreMute, originalAudioMuted, restoreKeyboardLayout;
        string? deviceName;
        uint originalOrientation;
        IReadOnlyList<string>? disabledAdapters;
        KeyboardLayoutBackup? keyboardLayoutBackup;

        lock (_sync)
        {
            mouseCts = _mouseCts; _mouseCts = null;
            restoreMouse = _mousePrankActive; originalMouseSwapped = _originalMouseSwapped; _mousePrankActive = false;

            screenCts = _screenCts; _screenCts = null;
            restoreScreen = _screenPrankActive; deviceName = _flippedDeviceName; originalOrientation = _originalOrientation; _screenPrankActive = false;

            taskMgrCts = _taskMgrCts; _taskMgrCts = null;
            restoreTaskMgr = _taskMgrPrankActive; _taskMgrPrankActive = false;

            keyboardCts = _keyboardLockCts; _keyboardLockCts = null;
            restoreKeyboard = _keyboardLockActive; _keyboardLockActive = false;

            mouseLockCts = _mouseLockCts; _mouseLockCts = null;
            restoreMouseLock = _mouseLockActive; _mouseLockActive = false;

            internetCts = _internetCts; _internetCts = null;
            restoreInternet = _internetPrankActive; disabledAdapters = _disabledAdapters; _disabledAdapters = null; _internetPrankActive = false;

            muteCts = _muteCts; _muteCts = null;
            restoreMute = _mutePrankActive; originalAudioMuted = _originalAudioMuted; _mutePrankActive = false;

            keyboardLayoutCts = _keyboardLayoutCts; _keyboardLayoutCts = null;
            restoreKeyboardLayout = _keyboardLayoutPrankActive; keyboardLayoutBackup = _keyboardLayoutBackup;
            _keyboardLayoutBackup = null; _keyboardLayoutPrankActive = false;

            restoreWinlocker = _winlockerPrankActive; _winlockerPrankActive = false;
        }

        CancelAndDispose(mouseCts);
        CancelAndDispose(screenCts);
        CancelAndDispose(taskMgrCts);
        CancelAndDispose(keyboardCts);
        CancelAndDispose(mouseLockCts);
        CancelAndDispose(internetCts);
        CancelAndDispose(muteCts);
        CancelAndDispose(keyboardLayoutCts);

        if (restoreMouse) _adapter.SetMouseSwapped(originalMouseSwapped);
        if (restoreScreen) _adapter.TryRestoreScreenOrientation(deviceName, originalOrientation);
        if (restoreTaskMgr)
        {
            _adapter.TrySetTaskManagerDisabled(false);
            TaskManagerStateChanged?.Invoke(_adapter.IsTaskManagerDisabled());
        }
        if (restoreKeyboard) _adapter.TrySetKeyboardLocked(false);
        if (restoreMouseLock) _adapter.TrySetMouseLocked(false);
        if (restoreInternet && disabledAdapters is { Count: > 0 }) _adapter.RestoreInternet(disabledAdapters);
        if (restoreMute) _adapter.TrySetAudioMuted(originalAudioMuted);
        if (restoreKeyboardLayout && keyboardLayoutBackup != null) _adapter.RestoreKeyboardLayouts(keyboardLayoutBackup);
        if (restoreWinlocker) WinlockerCloseRequested?.Invoke();
        _adapter.CloseFakeSystemErrors();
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
        var list = new List<CapriPrankType>(15);
        if (_options.MouseInversionEnabled && !_mousePrankActive) list.Add(CapriPrankType.MouseInversion);
        if (_options.ScreenFlipEnabled && !_screenPrankActive) list.Add(CapriPrankType.ScreenFlip);
        if (_options.DisableTaskManagerEnabled && !_taskMgrPrankActive && !_adapter.IsTaskManagerDisabled()) list.Add(CapriPrankType.DisableTaskManager);
        if (_options.WinlockerEnabled && !_winlockerPrankActive) list.Add(CapriPrankType.Winlocker);
        if (_options.KeyboardLockEnabled && !_keyboardLockActive) list.Add(CapriPrankType.KeyboardLock);
        if (_options.CrashSpotifyEnabled) list.Add(CapriPrankType.CrashSpotify);
        if (_options.CrashSteamEnabled) list.Add(CapriPrankType.CrashSteam);
        if (_options.DisconnectInternetEnabled && !_internetPrankActive) list.Add(CapriPrankType.DisconnectInternet);
        if (_options.MuteSoundEnabled && !_mutePrankActive && !_adapter.IsAudioMuted()) list.Add(CapriPrankType.MuteSound);
        if (_options.CrashDiscordEnabled) list.Add(CapriPrankType.CrashDiscord);
        if (_options.CrashBrowserEnabled) list.Add(CapriPrankType.CrashBrowser);
        if (_options.FakeSystemErrorsEnabled) list.Add(CapriPrankType.FakeSystemErrors);
        if (_options.MouseLockEnabled && !_mouseLockActive) list.Add(CapriPrankType.MouseLock);
        if (_options.BrowserSearchEnabled) list.Add(CapriPrankType.BrowserSearch);
        if (_options.KeyboardLayoutEnabled && !_keyboardLayoutPrankActive) list.Add(CapriPrankType.KeyboardLayoutSwap);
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
        string secretPassword;
        lock (_sync)
        {
            if (_disposed || _winlockerPrankActive) return false;

            _winlockerPrankActive = true;
            secretPassword = GenerateWeaklingPassword();
            result = new PrankTriggerResult(CapriPrankType.Winlocker, TimeSpan.Zero);
        }

        WinlockerRequested?.Invoke(monitorDeviceName, secretPassword);
        return true;
    }

    public void RestoreWinlocker()
    {
        bool shouldClose;
        lock (_sync)
        {
            shouldClose = _winlockerPrankActive;
            _winlockerPrankActive = false;
        }

        if (shouldClose) WinlockerCloseRequested?.Invoke();
    }

    private bool TryStartKeyboardLock(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _keyboardLockActive) return false;
            if (!_adapter.TrySetKeyboardLocked(true)) return false;

            _keyboardLockActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(KeyboardLockMinSeconds, KeyboardLockMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _keyboardLockCts = cts;
            ScheduleRestore(duration, RestoreKeyboardLock, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.KeyboardLock, duration);
            return true;
        }
    }

    private void RestoreKeyboardLock()
    {
        bool shouldRestore;
        lock (_sync)
        {
            shouldRestore = _keyboardLockActive;
            _keyboardLockActive = false;
            _keyboardLockCts?.Dispose();
            _keyboardLockCts = null;
        }
        if (shouldRestore) _adapter.TrySetKeyboardLocked(false);
    }

    private bool TryStartMouseLock(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _mouseLockActive) return false;
            if (!_adapter.TrySetMouseLocked(true)) return false;

            _mouseLockActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(MediumPrankMinSeconds, MediumPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _mouseLockCts = cts;
            ScheduleRestore(duration, RestoreMouseLock, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.MouseLock, duration);
            return true;
        }
    }

    private void RestoreMouseLock()
    {
        bool shouldRestore;
        lock (_sync)
        {
            shouldRestore = _mouseLockActive;
            _mouseLockActive = false;
            _mouseLockCts?.Dispose();
            _mouseLockCts = null;
        }
        if (shouldRestore) _adapter.TrySetMouseLocked(false);
    }

    private bool TryStartCrashApp(CapriPrankType type, string[] processNames, out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed) return false;
        }
        if (!_adapter.TryCrashProcesses(processNames)) return false;
        result = new PrankTriggerResult(type, TimeSpan.Zero);
        return true;
    }

    private bool TryStartDisconnectInternet(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _internetPrankActive) return false;
            if (!_adapter.TryDisconnectInternet(out IReadOnlyList<string> adapters) || adapters.Count == 0) return false;

            _disabledAdapters = adapters;
            _internetPrankActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(MediumPrankMinSeconds, MediumPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _internetCts = cts;
            ScheduleRestore(duration, RestoreInternet, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.DisconnectInternet, duration);
            return true;
        }
    }

    private void RestoreInternet()
    {
        bool shouldRestore;
        IReadOnlyList<string>? adapters;
        lock (_sync)
        {
            shouldRestore = _internetPrankActive;
            adapters = _disabledAdapters;
            _disabledAdapters = null;
            _internetPrankActive = false;
            _internetCts?.Dispose();
            _internetCts = null;
        }
        if (shouldRestore && adapters is { Count: > 0 }) _adapter.RestoreInternet(adapters);
    }

    private bool TryStartMuteSound(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _mutePrankActive || _adapter.IsAudioMuted()) return false;
            if (!_adapter.TrySetAudioMuted(true)) return false;

            _originalAudioMuted = false;
            _mutePrankActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(_random.Next(MediumPrankMinSeconds, MediumPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _muteCts = cts;
            ScheduleRestore(duration, RestoreMuteSound, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.MuteSound, duration);
            return true;
        }
    }

    private void RestoreMuteSound()
    {
        bool shouldRestore, original;
        lock (_sync)
        {
            shouldRestore = _mutePrankActive;
            original = _originalAudioMuted;
            _mutePrankActive = false;
            _muteCts?.Dispose();
            _muteCts = null;
        }
        if (shouldRestore) _adapter.TrySetAudioMuted(original);
    }

    private bool TryStartFakeSystemErrors(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync) { if (_disposed) return false; }

        int count = _random.Next(3, 5);
        var selected = new List<(string Title, string Message)>(count);
        var indices = new List<int>(FakeErrorTemplates.Length);
        for (int i = 0; i < FakeErrorTemplates.Length; i++) indices.Add(i);
        for (int i = 0; i < count && indices.Count > 0; i++)
        {
            int pick = _random.Next(indices.Count);
            selected.Add(FakeErrorTemplates[indices[pick]]);
            indices.RemoveAt(pick);
        }

        if (!_adapter.TryShowFakeSystemErrors(selected)) return false;
        result = new PrankTriggerResult(CapriPrankType.FakeSystemErrors, TimeSpan.Zero);
        return true;
    }

    private bool TryStartBrowserSearch(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync) { if (_disposed) return false; }

        string query = CapriBrowserSearchQueries[_random.Next(CapriBrowserSearchQueries.Length)];
        string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
        if (!_adapter.TryOpenBrowserUrl(url)) return false;

        result = new PrankTriggerResult(CapriPrankType.BrowserSearch, TimeSpan.Zero);
        return true;
    }

    private bool TryStartKeyboardLayoutSwap(out PrankTriggerResult result)
    {
        result = default;
        lock (_sync)
        {
            if (_disposed || _keyboardLayoutPrankActive) return false;
            if (!_adapter.TrySwapKeyboardLayouts(out KeyboardLayoutBackup? backup) || backup == null)
                return false;

            _keyboardLayoutBackup = backup;
            _keyboardLayoutPrankActive = true;
            TimeSpan duration = TimeSpan.FromSeconds(
                _random.Next(KeyboardLayoutPrankMinSeconds, KeyboardLayoutPrankMaxSeconds + 1));
            var cts = new CancellationTokenSource();
            _keyboardLayoutCts = cts;
            ScheduleRestore(duration, RestoreKeyboardLayoutSwap, cts.Token);
            result = new PrankTriggerResult(CapriPrankType.KeyboardLayoutSwap, duration);
            return true;
        }
    }

    private void RestoreKeyboardLayoutSwap()
    {
        bool shouldRestore;
        KeyboardLayoutBackup? backup;
        lock (_sync)
        {
            shouldRestore = _keyboardLayoutPrankActive;
            backup = _keyboardLayoutBackup;
            _keyboardLayoutBackup = null;
            _keyboardLayoutPrankActive = false;
            _keyboardLayoutCts?.Dispose();
            _keyboardLayoutCts = null;
        }

        if (shouldRestore && backup != null)
        {
            _adapter.RestoreKeyboardLayouts(backup);
        }
    }

    private static readonly string[] WeaklingPasswords =
    [
        "я_слабак",
        "сдаюсь_капри",
        "я_нуб_помогите",
        "слишком_сложно",
        "слабак_без_скилла",
        "капри_пощади"
    ];

    private string? _lastWinlockerPassword;

    private string GenerateWeaklingPassword()
    {
        if (WeaklingPasswords.Length == 1) return WeaklingPasswords[0];

        int index = _random.Next(WeaklingPasswords.Length);
        string candidate = WeaklingPasswords[index];
        if (string.Equals(candidate, _lastWinlockerPassword, StringComparison.Ordinal))
        {
            candidate = WeaklingPasswords[(index + 1) % WeaklingPasswords.Length];
        }

        _lastWinlockerPassword = candidate;
        return candidate;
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
