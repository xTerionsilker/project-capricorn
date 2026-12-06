using System.Globalization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class PerformanceService
{
    /// <summary>Порог перегрева в градусах Цельсия.</summary>
    public const double OverheatThresholdC = 80.0;

    /// <summary>Процент занятого объёма.</summary>
    /// <param name="used">Занято.</param>
    /// <param name="total">Всего.</param>
    public static double CalculateUsagePercent(double used, double total) =>
        total <= 0 ? 0 : Math.Clamp(used / total * 100.0, 0, 100);

    /// <summary>Скорость в Кбит/с по приросту байтов.</summary>
    /// <param name="bytesDelta">Прирост байтов.</param>
    /// <param name="seconds">Интервал в секундах.</param>
    public static double CalculateKbps(long bytesDelta, double seconds) =>
        seconds <= 0 || bytesDelta <= 0 ? 0 : bytesDelta * 8.0 / 1000.0 / seconds;

    /// <summary>Переводит показание счётчика из Кельвинов в Цельсии.</summary>
    /// <param name="kelvin">Температура в К, либо <c>null</c>.</param>
    public static double? ToCelsius(double? kelvin) =>
        kelvin is null ? null : Math.Max(-273.15, kelvin.Value - 273.15);

    /// <summary>Форматирует скорость для HUD.</summary>
    /// <param name="kbps">Скорость в Кбит/с.</param>
    public static string FormatRate(double kbps) =>
        string.Format(CultureInfo.InvariantCulture,
            kbps >= 1000 ? "{0:F1} Мбит/с" : "{0:F0} Кбит/с",
            kbps >= 1000 ? kbps / 1000 : kbps);

    /// <summary>Форматирует температуру для HUD.</summary>
    /// <param name="celsius">Температура в °C, либо <c>null</c>.</param>
    public static string FormatTemperature(double? celsius) =>
        celsius is null ? "—" : string.Format(CultureInfo.InvariantCulture, "{0:F0}°C", celsius.Value);

    /// <summary>Строит компактную текстовую сводку для облачка Капри.</summary>
    /// <param name="snapshot">Снимок телеметрии.</param>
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
