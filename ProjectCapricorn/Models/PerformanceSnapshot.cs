namespace ProjectCapricorn.Models;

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
    public bool IsOverheated => TemperatureC is >= 80.0;
}
