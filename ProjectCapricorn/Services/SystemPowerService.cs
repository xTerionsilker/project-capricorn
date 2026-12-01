using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectCapricorn.Services;

public enum SystemPowerAction
{
    Shutdown = 0,
    Restart = 1,
    Lock = 2
}

public interface ISystemPowerService
{
    void Shutdown();
    void Restart();
    bool Lock();
}

public sealed class SystemPowerService : ISystemPowerService
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    public void Shutdown()
    {
        Process.Start(new ProcessStartInfo("shutdown", "/s /t 0")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        });
    }

    public void Restart()
    {
        Process.Start(new ProcessStartInfo("shutdown", "/r /t 0")
        {
            CreateNoWindow = true,
            UseShellExecute = false
        });
    }

    public bool Lock() => LockWorkStation();
}