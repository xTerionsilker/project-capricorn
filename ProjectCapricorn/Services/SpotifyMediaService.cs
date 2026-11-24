using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectCapricorn.Services;

public class SpotifyMediaService
{
    private const int WmAppCommand = 0x0319;
    private const int AppCommandMediaNextTrack = 11;
    private const int AppCommandMediaPreviousTrack = 12;
    private const int AppCommandMediaStop = 13;
    private const int AppCommandMediaPlayPause = 14;

    private const byte VkMediaNextTrack = 0xB0;
    private const byte VkMediaPrevTrack = 0xB1;
    private const byte VkMediaPlayPause = 0xB3;
    private const int KeyEventFKeyUp = 0x0002;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public bool IsSpotifyRunning()
    {
        return Process.GetProcessesByName("Spotify").Length > 0;
    }

    private IntPtr GetSpotifyMainWindowHandle()
    {
        var processes = Process.GetProcessesByName("Spotify");
        foreach (var proc in processes)
        {
            if (proc.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(proc.MainWindowTitle))
            {
                return proc.MainWindowHandle;
            }
        }
        return processes.Length > 0 ? processes[0].MainWindowHandle : IntPtr.Zero;
    }

    private void SendSpotifyCommand(int appCommand, byte fallbackVk)
    {
        IntPtr hwnd = GetSpotifyMainWindowHandle();
        if (hwnd != IntPtr.Zero)
        {
            SendMessage(hwnd, WmAppCommand, IntPtr.Zero, (IntPtr)(appCommand << 16));
            return;
        }

        keybd_event(fallbackVk, 0, 0, UIntPtr.Zero);
        keybd_event(fallbackVk, 0, KeyEventFKeyUp, UIntPtr.Zero);
    }
    public void Play()
    {
        SendSpotifyCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void Pause()
    {
        SendSpotifyCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void NextTrack()
    {
        SendSpotifyCommand(AppCommandMediaNextTrack, VkMediaNextTrack);
    }

    public void PreviousTrack()
    {
        SendSpotifyCommand(AppCommandMediaPreviousTrack, VkMediaPrevTrack);
    }

    public bool SearchAndPlay(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        string uri = "spotify:search:" + Uri.EscapeDataString(query.Trim());
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
