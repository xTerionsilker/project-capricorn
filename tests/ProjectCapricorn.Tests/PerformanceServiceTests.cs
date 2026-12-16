using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Tests;

public class PerformanceServiceTests
{
    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(25, 100, 25)]
    [InlineData(50, 200, 25)]
    [InlineData(300, 100, 100)]
    [InlineData(10, 0, 0)]
    public void CalculateUsagePercent_ClampsAndHandlesZero(double used, double total, double expected) =>
        Assert.Equal(expected, PerformanceService.CalculateUsagePercent(used, total));

    [Theory]
    [InlineData(125000, 1, 1000)]
    [InlineData(0, 5, 0)]
    [InlineData(1000, 0, 0)]
    public void CalculateKbps_ConvertsBytesToKilobits(long delta, double seconds, double expected) =>
        Assert.Equal(expected, PerformanceService.CalculateKbps(delta, seconds));

    [Theory]
    [InlineData(323.15, 50.0)]
    [InlineData(0.0, -273.15)]
    public void ToCelsius_ConvertsKelvin(double kelvin, double expected) =>
        Assert.Equal(expected, PerformanceService.ToCelsius(kelvin)!.Value, 6);

    [Fact]
    public void ToCelsius_NoSensor_ReturnsNull() =>
        Assert.Null(PerformanceService.ToCelsius(null));

    [Theory]
    [InlineData(500, "500 Кбит/с")]
    [InlineData(2500, "2.5 Мбит/с")]
    public void FormatRate_UsesFriendlyUnits(double kbps, string expected) =>
        Assert.Equal(expected, PerformanceService.FormatRate(kbps));

    [Theory]
    [InlineData(0, false)]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(60, true)]
    public void IsSlowCounterDue_RespectsTenSecondThrottle(int secondsSinceRefresh, bool expected)
    {
        var lastRefresh = new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, PerformanceService.IsSlowCounterDue(lastRefresh, lastRefresh.AddSeconds(secondsSinceRefresh)));
        Assert.Equal(TimeSpan.FromSeconds(10), PerformanceService.SlowCounterMinInterval);
    }

    [Fact]
    public void IsSlowCounterDue_NeverRefreshed_IsDue()
    {
        Assert.True(PerformanceService.IsSlowCounterDue(
            DateTimeOffset.MinValue,
            new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Snapshot_OverheatThreshold_IsEightyDegrees()
    {
        var cold = new PerformanceSnapshot(0, null, 0, 0, 0, 0, 0, 0, 0, 0, 79.9, default);
        var hot = new PerformanceSnapshot(0, null, 0, 0, 0, 0, 0, 0, 0, 0, 80.0, default);

        Assert.False(cold.IsOverheated);
        Assert.True(hot.IsOverheated);
    }

    [Fact]
    public void FormatSummary_ContainsAllMetrics()
    {
        var snapshot = new PerformanceSnapshot(12, 34, 50, 8, 16, 60, 120, 200, 500, 250, 65, default);

        string summary = PerformanceService.FormatSummary(snapshot);

        Assert.Contains("CPU 12%", summary);
        Assert.Contains("GPU 34%", summary);
        Assert.Contains("RAM 8.0/16.0 ГБ (50%)", summary);
        Assert.Contains("диск 60%", summary);
        Assert.Contains("↓500 Кбит/с", summary);
        Assert.Contains("↑250 Кбит/с", summary);
        Assert.Contains("65°C", summary);
    }
}
