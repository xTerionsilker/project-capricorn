using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace ProjectCapricorn.Services;

public sealed partial class Win32PrankSystemAdapter
{
    private const string ChineseKlid = "00000804";
    private const string ArabicKlid = "00000401";
    private const uint KlfActivate = 0x00000001;
    private const uint KlfSubstituteOk = 0x00000002;
    private const uint WmInputLangChangeRequest = 0x0050;
    private const uint SpiSetDefaultInputLang = 0x005A;
    private const uint SpifSendChange = 0x0002;
    private const int KlNameLength = 9;
    private static readonly IntPtr HwndBroadcast = new(0xFFFF);

    public bool TrySwapKeyboardLayouts(out KeyboardLayoutBackup? backup)
    {
        backup = null;
        int count = GetKeyboardLayoutList(0, null);
        if (count <= 0) return false;

        var handles = new IntPtr[count];
        int actual = GetKeyboardLayoutList(count, handles);
        if (actual <= 0) return false;

        IntPtr activeHandle = GetForegroundKeyboardLayout();
        if (activeHandle == IntPtr.Zero) activeHandle = handles[0];

        var originalLayouts = CaptureKeyboardLayoutEntries(handles, actual);
        IntPtr chineseHkl = LoadKeyboardLayout(ChineseKlid, KlfActivate | KlfSubstituteOk);
        IntPtr arabicHkl = LoadKeyboardLayout(ArabicKlid, KlfActivate | KlfSubstituteOk);
        if (chineseHkl == IntPtr.Zero && arabicHkl == IntPtr.Zero) return false;

        var temporaryHandles = new List<IntPtr>(2);
        AddIfNotOriginal(chineseHkl, originalLayouts, temporaryHandles);
        AddIfNotOriginal(arabicHkl, originalLayouts, temporaryHandles);

        foreach (KeyboardLayoutEntry entry in originalLayouts)
        {
            if (entry.Handle != chineseHkl && entry.Handle != arabicHkl)
            {
                UnloadKeyboardLayout(entry.Handle);
            }
        }

        IntPtr activeNew = chineseHkl != IntPtr.Zero ? chineseHkl : arabicHkl;
        SetDefaultAndBroadcastLayout(activeNew);

        backup = new KeyboardLayoutBackup(originalLayouts, activeHandle, temporaryHandles);
        return true;
    }

    public void RestoreKeyboardLayouts(KeyboardLayoutBackup backup)
    {
        IntPtr restoredActive = IntPtr.Zero;
        foreach (KeyboardLayoutEntry entry in backup.OriginalLayouts)
        {
            IntPtr loaded = LoadKeyboardLayout(entry.Klid, KlfActivate | KlfSubstituteOk);
            if (entry.Handle == backup.OriginalActiveHandle && loaded != IntPtr.Zero)
            {
                restoredActive = loaded;
            }
            else if (restoredActive == IntPtr.Zero && loaded != IntPtr.Zero)
            {
                restoredActive = loaded;
            }
        }

        if (restoredActive != IntPtr.Zero)
        {
            SetDefaultAndBroadcastLayout(restoredActive);
        }

        foreach (IntPtr tempHandle in backup.TemporaryHandles)
        {
            UnloadKeyboardLayout(tempHandle);
        }
    }

    private static List<KeyboardLayoutEntry> CaptureKeyboardLayoutEntries(IntPtr[] handles, int count)
    {
        var entries = new List<KeyboardLayoutEntry>(count);
        IntPtr selfOriginal = GetKeyboardLayout(0);
        var nameBuffer = new StringBuilder(KlNameLength);

        try
        {
            for (int i = 0; i < count; i++)
            {
                IntPtr hkl = handles[i];
                ActivateKeyboardLayout(hkl, 0);
                nameBuffer.Clear();
                string klid = GetKeyboardLayoutName(nameBuffer) && nameBuffer.Length > 0
                    ? nameBuffer.ToString()
                    : $"{(uint)hkl.ToInt64() & 0xFFFF:X8}";
                entries.Add(new KeyboardLayoutEntry(hkl, klid));
            }
        }
        finally
        {
            if (selfOriginal != IntPtr.Zero)
            {
                ActivateKeyboardLayout(selfOriginal, 0);
            }
        }

        return entries;
    }

    private static IntPtr GetForegroundKeyboardLayout()
    {
        IntPtr fgWindow = GetForegroundWindow();
        uint fgThread = fgWindow != IntPtr.Zero ? GetWindowThreadProcessId(fgWindow, out _) : 0;
        return GetKeyboardLayout(fgThread);
    }

    private static void AddIfNotOriginal(
        IntPtr handle,
        List<KeyboardLayoutEntry> originalLayouts,
        List<IntPtr> temporaryHandles)
    {
        if (handle == IntPtr.Zero) return;
        foreach (KeyboardLayoutEntry entry in originalLayouts)
        {
            if (entry.Handle == handle) return;
        }
        temporaryHandles.Add(handle);
    }

    private static void SetDefaultAndBroadcastLayout(IntPtr hkl)
    {
        IntPtr hklCopy = hkl;
        SystemParametersInfo(SpiSetDefaultInputLang, 0, ref hklCopy, SpifSendChange);
        PostMessage(HwndBroadcast, WmInputLangChangeRequest, IntPtr.Zero, hkl);
    }

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int nBuff, [Out] IntPtr[]? lpList);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);

    [DllImport("user32.dll")]
    private static extern IntPtr ActivateKeyboardLayout(IntPtr hkl, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetKeyboardLayoutName(StringBuilder pwszKLID);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnloadKeyboardLayout(IntPtr hkl);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, ref IntPtr pvParam, uint fWinIni);
}
