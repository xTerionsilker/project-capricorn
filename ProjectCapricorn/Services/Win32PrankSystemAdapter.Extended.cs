using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

namespace ProjectCapricorn.Services;

public sealed partial class Win32PrankSystemAdapter
{
    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const uint WmQuit = 0x0012;
    private const uint WmClose = 0x0010;
    private const uint PmNoRemove = 0x0000;
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;
    private const uint MbSystemModal = 0x00001000;
    private const uint MbSetForeground = 0x00010000;

    private readonly object _hookSync = new();
    private readonly SystemVolumeService _volumeService = new();
    private readonly List<uint> _fakeErrorThreadIds = [];

    private Thread? _keyboardHookThread;
    private uint _keyboardHookThreadId;
    private IntPtr _keyboardHookHandle;
    private LowLevelProc? _keyboardHookProc;

    private Thread? _mouseHookThread;
    private uint _mouseHookThreadId;
    private IntPtr _mouseHookHandle;
    private LowLevelProc? _mouseHookProc;

    public bool TrySetKeyboardLocked(bool locked) =>
        SetLowLevelHook(
            locked,
            WhKeyboardLl,
            ref _keyboardHookThread,
            ref _keyboardHookThreadId,
            ref _keyboardHookHandle,
            ref _keyboardHookProc,
            "CapriKeyboardLock");

    public bool TrySetMouseLocked(bool locked) =>
        SetLowLevelHook(
            locked,
            WhMouseLl,
            ref _mouseHookThread,
            ref _mouseHookThreadId,
            ref _mouseHookHandle,
            ref _mouseHookProc,
            "CapriMouseLock");

    private bool SetLowLevelHook(
        bool locked,
        int hookType,
        ref Thread? hookThread,
        ref uint threadId,
        ref IntPtr hookHandle,
        ref LowLevelProc? hookProc,
        string threadName)
    {
        if (locked)
        {
            lock (_hookSync)
            {
                if (hookHandle != IntPtr.Zero) return true;
                var ready = new ManualResetEventSlim(false);
                bool installed = false;
                bool abandoned = false;
                IntPtr localHook = IntPtr.Zero;
                uint localTid = 0;
                LowLevelProc proc = (nCode, wParam, lParam) =>
                    nCode >= 0 ? (IntPtr)1 : CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
                hookProc = proc;

                var thread = new Thread(() =>
                {
                    localTid = GetCurrentThreadId();
                    // Создаём очередь сообщений потока до сигнала ready, чтобы PostThreadMessage(WM_QUIT) не потерялся
                    PeekMessage(out _, IntPtr.Zero, 0, 0, PmNoRemove);
                    using Process curProc = Process.GetCurrentProcess();
                    using ProcessModule? mod = curProc.MainModule;
                    IntPtr hMod = mod != null ? GetModuleHandle(mod.ModuleName) : IntPtr.Zero;
                    localHook = SetWindowsHookEx(hookType, proc, hMod, 0);
                    installed = localHook != IntPtr.Zero;
                    if (Volatile.Read(ref abandoned))
                    {
                        if (installed) UnhookWindowsHookEx(localHook);
                        return;
                    }
                    ready.Set();
                    if (!installed) return;

                    while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        TranslateMessage(ref msg);
                        DispatchMessage(ref msg);
                    }
                    UnhookWindowsHookEx(localHook);
                })
                {
                    IsBackground = true,
                    Name = threadName
                };

                thread.Start();
                if (!ready.Wait(TimeSpan.FromSeconds(2)))
                {
                    Volatile.Write(ref abandoned, true);
                    hookProc = null;
                    return false;
                }
                ready.Dispose();
                if (!installed)
                {
                    hookProc = null;
                    return false;
                }

                hookThread = thread;
                threadId = localTid;
                hookHandle = localHook;
                return true;
            }
        }

        Thread? toJoin;
        uint tidToQuit;
        lock (_hookSync)
        {
            if (hookHandle == IntPtr.Zero) return true;
            toJoin = hookThread;
            tidToQuit = threadId;
            hookThread = null;
            threadId = 0;
            hookHandle = IntPtr.Zero;
            hookProc = null;
        }

        if (tidToQuit != 0) PostThreadMessage(tidToQuit, WmQuit, IntPtr.Zero, IntPtr.Zero);
        toJoin?.Join(TimeSpan.FromMilliseconds(500));
        return true;
    }

    public bool TryCrashProcesses(IReadOnlyList<string> processNames)
    {
        bool killedAny = false;
        foreach (string name in processNames)
        {
            Process[] processes;
            try { processes = Process.GetProcessesByName(name); }
            catch { continue; }

            foreach (Process proc in processes)
            {
                try
                {
                    proc.Kill(entireProcessTree: true);
                    killedAny = true;
                }
                catch { }
                finally { proc.Dispose(); }
            }
        }
        return killedAny;
    }

    public bool TryDisconnectInternet(out IReadOnlyList<string> disabledAdapters)
    {
        var disabled = new List<string>();
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up) continue;
                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                if (RunNetshInterface(nic.Name, enable: false))
                {
                    disabled.Add(nic.Name);
                }
            }
        }
        catch { }

        disabledAdapters = disabled;
        return disabled.Count > 0;
    }

    public void RestoreInternet(IReadOnlyList<string> disabledAdapters)
    {
        foreach (string name in disabledAdapters)
        {
            RunNetshInterface(name, enable: true);
        }
    }

    private static bool RunNetshInterface(string interfaceName, bool enable)
    {
        try
        {
            string state = enable ? "enabled" : "disabled";
            var psi = new ProcessStartInfo("netsh", $"interface set interface name=\"{interfaceName}\" admin={state}")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using Process? proc = Process.Start(psi);
            if (proc == null) return false;
            if (!proc.WaitForExit(3000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                return false;
            }
            return proc.ExitCode == 0;
        }
        catch { return false; }
    }

    public bool IsAudioMuted()
    {
        try { return _volumeService.IsMuted(); }
        catch { return false; }
    }

    public bool TrySetAudioMuted(bool muted)
    {
        try
        {
            _volumeService.SetMute(muted);
            return true;
        }
        catch { return false; }
    }

    private int _fakeErrorGeneration;

    public bool TryShowFakeSystemErrors(IReadOnlyList<(string Title, string Message)> errors)
    {
        if (errors.Count == 0) return false;
        int generation = Volatile.Read(ref _fakeErrorGeneration);
        for (int i = 0; i < errors.Count; i++)
        {
            (string title, string message) = errors[i];
            int delayMs = i * 250;
            var thread = new Thread(() =>
            {
                if (delayMs > 0) Thread.Sleep(delayMs);
                if (Volatile.Read(ref _fakeErrorGeneration) != generation) return;
                uint tid = GetCurrentThreadId();
                lock (_hookSync)
                {
                    if (Volatile.Read(ref _fakeErrorGeneration) != generation) return;
                    _fakeErrorThreadIds.Add(tid);
                }
                try
                {
                    _ = MessageBox(IntPtr.Zero, message, title, MbOk | MbIconError | MbSystemModal | MbSetForeground);
                }
                finally
                {
                    lock (_hookSync) { _fakeErrorThreadIds.Remove(tid); }
                }
            })
            {
                IsBackground = true,
                Name = $"CapriFakeError_{i}"
            };
            thread.Start();
        }
        return true;
    }

    public void CloseFakeSystemErrors()
    {
        Interlocked.Increment(ref _fakeErrorGeneration);
        uint[] tids;
        lock (_hookSync)
        {
            if (_fakeErrorThreadIds.Count == 0) return;
            tids = [.. _fakeErrorThreadIds];
        }

        foreach (uint tid in tids)
        {
            EnumThreadWindows(tid, (hwnd, _) =>
            {
                PostMessage(hwnd, WmClose, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
        }
    }

    public bool TryOpenBrowserUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return true;
        }
        catch { return false; }
    }

    private delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
    private delegate bool EnumThreadWndProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint dwThreadId, EnumThreadWndProc lpfn, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
