using System.Diagnostics;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Собирает телеметрию через системные счётчики и Win32-API. Все сбои датчиков
/// превращаются в нули/<code>null</code>, чтобы островок всегда оставался рабочим.
/// </summary>
public sealed partial class PerformanceService : IPerformanceService
{
    private PerformanceCounter? _cpuCounter;
    private PerformanceCounter? _gpuCounter;
    private PerformanceCounter? _thermalCounter;
    private (long Received, long Sent, DateTimeOffset At)? _lastNetwork;
    private bool _countersInitialized;

    /// <inheritdoc />
    public PerformanceSnapshot GetSnapshot()
    {
        EnsureCountersInitialized();

        double cpu = ReadPercent(_cpuCounter);
        double? gpu = ReadNullablePercent(_gpuCounter);
        (double ramPercent, double ramUsed, double ramTotal) = ReadMemory();
        (double diskPercent, double diskUsed, double diskTotal) = ReadDisk();
        (double download, double upload) = ReadNetworkRates();
        double? temperature = ToCelsius(ReadRawValue(_thermalCounter));

        return new PerformanceSnapshot(
            cpu, gpu, ramPercent, ramUsed, ramTotal, diskPercent, diskUsed, diskTotal,
            download, upload, temperature, DateTimeOffset.UtcNow);
    }

    private void EnsureCountersInitialized()
    {
        if (_countersInitialized) return;
        _countersInitialized = true;
        _cpuCounter = TryCreateCounter("Processor", "% Processor Time", "_Total");
        _gpuCounter = CreateGpuCounter();
        _thermalCounter = TryCreateCounter("Thermal Zone Information", "Temperature", "_Total");
    }

    private static PerformanceCounter? TryCreateCounter(string category, string counter, string instance)
    {
        try
        {
            var result = new PerformanceCounter(category, counter, instance) { ReadOnly = true };
            _ = result.NextValue(); // Первое чтение всегда возвращает 0 — разогреваем счётчик.
            return result;
        }
        catch
        {
            return null;
        }
    }

    private static PerformanceCounter? CreateGpuCounter()
    {
        try
        {
            string[] instances = new PerformanceCounterCategory("GPU Engine").GetInstanceNames();
            string? instance = Array.Find(instances, name => name == "__Total")
                ?? Array.Find(instances, name => name.StartsWith("engtype_3D", StringComparison.OrdinalIgnoreCase));
            return instance is null ? null : TryCreateCounter("GPU Engine", "Utilization Percentage", instance);
        }
        catch
        {
            return null;
        }
    }

    private static double ReadPercent(PerformanceCounter? counter)
    {
        double? raw = ReadRawValue(counter);
        return raw is null ? 0 : Math.Clamp(raw.Value, 0, 100);
    }

    private static double? ReadNullablePercent(PerformanceCounter? counter)
    {
        double? raw = ReadRawValue(counter);
        return raw is null ? null : Math.Clamp(raw.Value, 0, 100);
    }

    private static double? ReadRawValue(PerformanceCounter? counter)
    {
        if (counter is null) return null;
        try
        {
            double value = counter.NextValue();
            return double.IsFinite(value) ? value : null;
        }
        catch
        {
            return null;
        }
    }
}
