using System.Globalization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class PerformanceService
{
    public const double OverheatThresholdC = 80.0;

    public static double CalculateUsagePercent(double used, double total) =>
        total <= 0 ? 0 : Math.Clamp(used / total * 100.0, 0, 100);

    public static double CalculateKbps(long bytesDelta, double seconds) =>
        seconds <= 0 || bytesDelta <= 0 ? 0 : bytesDelta * 8.0 / 1000.0 / seconds;

    public static double? ToCelsius(double? kelvin) =>
        kelvin is null ? null : Math.Max(-273.15, kelvin.Value - 273.15);

    public static string FormatRate(double kbps) =>
        string.Format(CultureInfo.InvariantCulture,
            kbps >= 1000 ? "{0:F1} Мбит/с" : "{0:F0} Кбит/с",
            kbps >= 1000 ? kbps / 1000 : kbps);

    public static string FormatTemperature(double? celsius) =>
        celsius is null ? "—" : string.Format(CultureInfo.InvariantCulture, "{0:F0}°C", celsius.Value);

    public static string FormatSummary(PerformanceSnapshot snapshot)
    {
        string gpu = snapshot.GpuPercent is null
            ? "—"
            : string.Format(CultureInfo.InvariantCulture, "{0:F0}%", snapshot.GpuPercent.Value);
        return string.Format(CultureInfo.InvariantCulture,
            "CPU {0:F0}% · GPU {1} · RAM {2:F1}/{3:F1} ГБ ({4:F0}%) · диск {5:F0}% · сеть ↓{6} ↑{7} · t° {8}",
            snapshot.CpuPercent,
            gpu,
            snapshot.RamUsedGb,
            snapshot.RamTotalGb,
            snapshot.RamPercent,
            snapshot.DiskPercent,
            FormatRate(snapshot.DownloadKbps),
            FormatRate(snapshot.UploadKbps),
            FormatTemperature(snapshot.TemperatureC));
    }
}
