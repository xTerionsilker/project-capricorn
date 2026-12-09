using System.Windows;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace RenderHarness;

internal static partial class Program
{
    private static PerformanceSnapshot Snap(double cpu, double? gpu, double ram, double downKbps, double? temp) =>
        new(cpu, gpu, ram, ram * 16 / 100.0, 16, ram * 0.8, 400, 500, downKbps, downKbps / 10, temp, DateTimeOffset.UtcNow);

    private static void FreezeBadgeOpacity(Window w, string name)
    {
        try
        {
            var el = Find<FrameworkElement>(w, name);
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.Opacity = 1.0;
        }
        catch (Exception ex) { Log.Add($"  badge freeze {name}: {ex.Message}"); }
    }

    private static void MusicPlaying()
    {
        var w = new MusicIslandWindow(new FakeMusic(), Sound);
        w.UpdateTrack(new MusicTrackInfo("Artist Name", "Track Title", true, TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(23), TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(45)), null);
        Pump(700);
        Render(w, "music-playing-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        Render(w, "music-playing-expanded");
        w.Hide();
    }

    private static void MusicPausedLong()
    {
        var w = new MusicIslandWindow(new FakeMusic(), Sound);
        w.UpdateTrack(new MusicTrackInfo(
            "Artist With A Very Long Name Featuring Another Artist And Guest Vocalists Live Version",
            "An Extremely Long Track Title That Absolutely Cannot Fit Into A Compact Island Width 0123456789",
            false, TimeSpan.Zero, TimeSpan.Zero), null);
        Pump(700);
        Render(w, "music-paused-long-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        Render(w, "music-paused-long-expanded");
        w.Hide();
    }

    private static void PerformanceNormal()
    {
        var w = new PerformanceIslandWindow();
        double[] hist = [12, 30, 55, 40, 70, 35, 48, 62, 28, 44, 51, 39];
        foreach (double c in hist) w.UpdateSnapshot(Snap(c, 45, 56, 12500, 55), null);
        Pump(700);
        Render(w, "performance-normal-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(200);
        w.UpdateSnapshot(Snap(39, 45, 56, 12500, 55), null);
        Pump(400);
        Render(w, "performance-normal-expanded");
        w.Hide();
    }

    private static void PerformanceOverheated()
    {
        var w = new PerformanceIslandWindow();
        foreach (double c in new[] { 88.0, 95, 100, 100 }) w.UpdateSnapshot(Snap(c, 100, 99, 999999, 87), null);
        Pump(700);
        Render(w, "performance-overheated-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        Render(w, "performance-overheated-expanded");
        w.Hide();
    }

    private static void PerformanceGpuNull()
    {
        var w = new PerformanceIslandWindow();
        w.UpdateSnapshot(Snap(0, null, 0, 0, null), null);
        Pump(700);
        Render(w, "performance-gpu-null-collapsed");
        w.Hide();
    }

    private static void BatteryEmpty()
    {
        var w = new BatteryIslandWindow();
        w.UpdateDevices([], null);
        Pump(700);
        Render(w, "battery-empty-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        Render(w, "battery-empty-expanded");
        w.Hide();
    }

    private static void BatteryTypical()
    {
        var w = new BatteryIslandWindow();
        w.UpdateDevices([
            new DeviceBatteryInfo("Logitech G Pro Wireless", DeviceCategory.Mouse, 92, false),
            new DeviceBatteryInfo("Keychron K8", DeviceCategory.Keyboard, 45, false),
            new DeviceBatteryInfo("Sony WH-1000XM5", DeviceCategory.Headphones, 8, true),
        ], null);
        Pump(700);
        FreezeBadgeOpacity(w, "CompactAlertBadge");
        Render(w, "battery-typical-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        FreezeBadgeOpacity(w, "ExpandedStatusBadge");
        Render(w, "battery-typical-expanded");
        w.Hide();
    }

    private static void BatteryManyLong()
    {
        var many = Enumerable.Range(1, 8).Select(i => new DeviceBatteryInfo(
            $"Very Long Bluetooth Device Name Number {i} With Extra Suffixes For Overflow Testing",
            (DeviceCategory)(i % 3), i * 11 % 100, i == 3)).ToList();
        var w = new BatteryIslandWindow();
        w.UpdateDevices(many, null);
        Pump(700);
        Render(w, "battery-many-long-collapsed");
        InvokePrivate(w, "SetExpandedMode", true);
        Pump(400);
        Render(w, "battery-many-long-expanded");
        w.Hide();
    }
}
