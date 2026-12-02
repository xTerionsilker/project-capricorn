using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ProjectCapricorn.Services;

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

    public bool TryFlipScreen180(string? deviceName, out uint previousOrientation) =>
        TrySetScreenOrientation(deviceName, null, out previousOrientation);

    public bool TryRestoreScreenOrientation(string? deviceName, uint orientation) =>
        TrySetScreenOrientation(deviceName, orientation, out _);

    private static bool TrySetScreenOrientation(
        string? deviceName,
        uint? explicitOrientation,
        out uint previousOrientation)
    {
        previousOrientation = 0;
        var devMode = CreateDevMode();
        if (!EnumDisplaySettingsEx(deviceName, EnumCurrentSettings, ref devMode, 0))
            return false;

        previousOrientation = devMode.dmDisplayOrientation;
        devMode.dmFields |= DmDisplayOrientation;
        devMode.dmDisplayOrientation = explicitOrientation ?? (previousOrientation + 2) % 4;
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
