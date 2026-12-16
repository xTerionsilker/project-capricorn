using System.Diagnostics;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class PerformanceService : IPerformanceService
{
    private PerformanceCounter? _cpuCounter;
    private PerformanceCounter? _gpuCounter;
    private PerformanceCounter? _thermalCounter;
    private (long Received, long Sent, DateTimeOffset At)? _lastNetwork;
    private bool _countersInitialized;
    private readonly Lock _sync = new();
    private DateTimeOffset _lastSlowCountersAt = DateTimeOffset.MinValue;
    private double? _cachedGpuPercent;
    private double? _cachedTemperatureCelsius;

    // GPU Engine и Thermal Zone — самые дорогие счётчики PDH: их показания почти не меняются
    // за секунды, поэтому перечитываем не чаще одного раза в SlowCounterMinInterval,
    // а CPU/RAM/диск/сеть снимаем на каждый вызов (их значения — производные от дельт).
    internal static readonly TimeSpan SlowCounterMinInterval = TimeSpan.FromSeconds(10);

    internal static bool IsSlowCounterDue(DateTimeOffset lastRefreshUtc, DateTimeOffset nowUtc) =>
        nowUtc - lastRefreshUtc >= SlowCounterMinInterval;

    public PerformanceSnapshot GetSnapshot()
    {
        // Снимок могут одновременно запросить островок и голосовая сводка:
        // счётчики и кэш сетевых дельт не потокобезопасны.
        lock (_sync)
        {
            EnsureCountersInitialized();

            DateTimeOffset now = DateTimeOffset.UtcNow;
            double cpu = ReadPercent(_cpuCounter);

            if (IsSlowCounterDue(_lastSlowCountersAt, now))
            {
                _cachedGpuPercent = ReadNullablePercent(_gpuCounter);
                _cachedTemperatureCelsius = ToCelsius(ReadRawValue(_thermalCounter));
                _lastSlowCountersAt = now;
            }

            (double ramPercent, double ramUsed, double ramTotal) = ReadMemory();
            (double diskPercent, double diskUsed, double diskTotal) = ReadDisk();
            (double download, double upload) = ReadNetworkRates();

            return new PerformanceSnapshot(
                cpu, _cachedGpuPercent, ramPercent, ramUsed, ramTotal, diskPercent, diskUsed, diskTotal,
                download, upload, _cachedTemperatureCelsius, now);
        }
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
