using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ProjectCapricorn.Services;

public interface IResourceLimiterService
{
    bool IsEnabled { get; }
    void Apply(bool enabled);
}

public sealed class ResourceLimiterService : IResourceLimiterService
{
    private const int ProcessPowerThrottling = 4;
    private const uint ProcessPowerThrottlingCurrentVersion = 1;
    private const uint ProcessPowerThrottlingExecutionSpeed = 0x1;

    public bool IsEnabled { get; private set; }

    public void Apply(bool enabled)
    {
        IsEnabled = enabled;

        try
        {
            using var process = Process.GetCurrentProcess();
            process.PriorityClass = enabled ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Normal;
            SetEcoQoS(process.Handle, enabled);

            if (enabled)
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(process.Handle, new IntPtr(-1), new IntPtr(-1));
            }
        }
        catch
        {
            // Ограничения ОС или прав не должны прерывать работу приложения
        }
    }

    private static void SetEcoQoS(IntPtr processHandle, bool enabled)
    {
        var state = new ProcessPowerThrottlingState
        {
            Version = ProcessPowerThrottlingCurrentVersion,
            ControlMask = ProcessPowerThrottlingExecutionSpeed,
            StateMask = enabled ? ProcessPowerThrottlingExecutionSpeed : 0
        };

        int size = Marshal.SizeOf<ProcessPowerThrottlingState>();
        SetProcessInformation(processHandle, ProcessPowerThrottling, ref state, size);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessPowerThrottlingState
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessInformation(
        IntPtr hProcess,
        int processInformationClass,
        ref ProcessPowerThrottlingState processInformation,
        int processInformationSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);
}
