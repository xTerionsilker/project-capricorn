namespace ProjectCapricorn.Models;

/// <summary>
/// Мгновенный снимок нагрузки системы для телеметрического HUD-островка и голосовой сводки.
/// </summary>
/// <param name="CpuPercent">Загрузка процессора, 0–100.</param>
/// <param name="GpuPercent">Загрузка GPU, 0–100, если счётчик доступен.</param>
/// <param name="RamPercent">Занятость оперативной памяти, 0–100.</param>
/// <param name="RamUsedGb">Использовано ОЗУ, ГБ.</param>
/// <param name="RamTotalGb">Всего ОЗУ, ГБ.</param>
/// <param name="DiskPercent">Занятость системного диска, 0–100.</param>
/// <param name="DiskUsedGb">Занято системного диска, ГБ.</param>
/// <param name="DiskTotalGb">Ёмкость системного диска, ГБ.</param>
/// <param name="DownloadKbps">Входящий трафик, Кбит/с.</param>
/// <param name="UploadKbps">Исходящий трафик, Кбит/с.</param>
/// <param name="TemperatureC">Температура процессора в °C, если датчик доступен.</param>
/// <param name="CapturedAtUtc">Момент снятия показаний (UTC).</param>
public readonly record struct PerformanceSnapshot(
    double CpuPercent,
    double? GpuPercent,
    double RamPercent,
    double RamUsedGb,
    double RamTotalGb,
    double DiskPercent,
    double DiskUsedGb,
    double DiskTotalGb,
    double DownloadKbps,
    double UploadKbps,
    double? TemperatureC,
    DateTimeOffset CapturedAtUtc)
{
    /// <summary>Превышен ли порог перегрева (80 °C).</summary>
    public bool IsOverheated => TemperatureC is >= 80.0;
}
