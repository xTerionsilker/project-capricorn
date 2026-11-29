using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class DeviceBatteryServiceTests
{
    [Fact]
    public void AppSettings_BatteryDefaults_AreExpected()
    {
        var settings = new AppSettings();
        Assert.True(settings.BatteryIslandEnabled);
        Assert.Equal(20, settings.BatteryLowThresholdPercent);
    }

    [Theory]
    [InlineData("MX Master 3S", null, DeviceCategory.Mouse)]
    [InlineData("Keychron K2", null, DeviceCategory.Keyboard)]
    [InlineData("WH-1000XM5", null, DeviceCategory.Headphones)]
    [InlineData("Unknown Gadget", new[] { "Input.Mouse" }, DeviceCategory.Mouse)]
    [InlineData("Unknown Gadget", new[] { "Audio.Headset" }, DeviceCategory.Headphones)]
    [InlineData("Generic Printer", null, null)]
    public void ClassifyDevice_IdentifiesExpectedCategory(
        string name,
        string[]? categories,
        DeviceCategory? expected)
    {
        DeviceCategory? actual = DeviceBatteryService.ClassifyDevice(name, categories);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void BuildDeviceList_FiltersDisconnectedDeduplicatesAndFlagsLow()
    {
        RawDeviceBatterySample[] samples =
        [
            new("MX Master 3S", 85, true),
            new("MX Master 3S", 85, true),
            new("Keychron K2", 15, true),
            new("WH-1000XM5", 90, false),
            new("Random Hub", 50, true)
        ];

        var result = DeviceBatteryService.BuildDeviceList(samples, lowThresholdPercent: 20);

        Assert.Equal(2, result.Count);
        Assert.Equal(DeviceCategory.Mouse, result[0].Category);
        Assert.False(result[0].IsLow);
        Assert.Equal(DeviceCategory.Keyboard, result[1].Category);
        Assert.True(result[1].IsLow);
    }

    [Fact]
    public void BuildDeviceList_DetectsHandsFreeBluetoothHeadphonesAndCleansName()
    {
        RawDeviceBatterySample[] samples =
        [
            new(
                "JBL Tune 520BT Hands-Free AG",
                40,
                true,
                InstanceId: @"BTHENUM\{0000111E-0000-1000-8000-00805F9B34FB}_VID&0001005D_PID&223B\7&379132C7")
        ];

        var result = DeviceBatteryService.BuildDeviceList(samples, lowThresholdPercent: 20);

        var dev = Assert.Single(result);
        Assert.Equal(DeviceCategory.Headphones, dev.Category);
        Assert.Equal("JBL Tune 520BT", dev.Name);
        Assert.Equal(40, dev.Percent);
        Assert.False(dev.IsLow);
    }

    [Fact]
    public void BuildDeviceList_IgnoresInvalidBatterySentinelAndUsesPnPClass()
    {
        RawDeviceBatterySample[] samples =
        [
            new("Custom BT Device", 255, true, ["Mouse"]),
            new("Custom BT Device", 75, true, ["Mouse"]),
            new("Custom Keys", 60, true, ["Keyboard"])
        ];

        var result = DeviceBatteryService.BuildDeviceList(samples, lowThresholdPercent: 20);

        Assert.Equal(2, result.Count);
        Assert.Equal(DeviceCategory.Mouse, result[0].Category);
        Assert.Equal(75, result[0].Percent);
        Assert.Equal(DeviceCategory.Keyboard, result[1].Category);
        Assert.Equal(60, result[1].Percent);
    }
}
