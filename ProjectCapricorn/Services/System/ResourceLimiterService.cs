using System.Diagnostics;
using System.Runtime;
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

    private ProcessPriorityClass? _originalPriority;
    private readonly Lock _sync = new();
    private readonly GCLatencyMode _originalLatencyMode = GCSettings.LatencyMode;

    public bool IsEnabled { get; private set; }

    public void Apply(bool enabled)
    {
        lock (_sync)
        {
            IsEnabled = enabled;

            try
            {
                using var process = Process.GetCurrentProcess();
                if (enabled)
                {
                    _originalPriority ??= process.PriorityClass;
                    if (_originalPriority != ProcessPriorityClass.Idle)
                        process.PriorityClass = ProcessPriorityClass.BelowNormal;
                }
                else if (_originalPriority is { } original)
                {
                    process.PriorityClass = original;
                    _originalPriority = null;
                }
                SetEcoQoS(process.Handle, enabled);

                // В жёстком режиме фоновые gen2-сборки не должны останавливать UI-поток:
                // SustainedLowLatency откладывает блокирующие сборки (цена — умеренный рост кучи,
                // при остановленной речи в этом режиме некритично). Отключая режим, возвращаем исходный.
                GCSettings.LatencyMode = enabled ? GCLatencyMode.SustainedLowLatency : _originalLatencyMode;

                if (enabled)
                {
                    GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false);
                    TrimWorkingSet(process.Handle);
                }
            }
            catch
            {
                // Ограничения ОС или прав не должны прерывать работу приложения
            }
        }
    }

    // EmptyWorkingSet выгружает страницы процесса из рабочего набора:
    // в Task Manager память сразу падает, ОС держит страницы в standby и возвращает по требованию.
    private static void TrimWorkingSet(IntPtr processHandle) =>
        EmptyWorkingSet(processHandle);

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
    private static extern bool EmptyWorkingSet(IntPtr hProcess);
}
