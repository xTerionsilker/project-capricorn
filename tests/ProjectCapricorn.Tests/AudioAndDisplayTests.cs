using System.Collections.Generic;
using System.Windows;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class AudioAndDisplayTests
{
    [Fact]
    public void AppSettings_NewAudioAndDisplayDefaults_AreExpected()
    {
        var settings = new AppSettings();
        Assert.Null(settings.MicrophoneDeviceName);
        Assert.Null(settings.SelectedMonitorDeviceName);
        Assert.False(settings.EffectsOnSelectedMonitorOnly);
    }

    [Fact]
    public void AudioInputDeviceHelper_ResolveDeviceIndex_MatchesByNameAndFallsBackToZero()
    {
        IReadOnlyList<AudioInputDeviceInfo> devices =
        [
            new(0, "Built-in Mic"),
            new(1, "HyperX SoloCast")
        ];

        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex(null, devices));
        Assert.Equal(1, AudioInputDeviceHelper.ResolveDeviceIndex("hyperx solocast", devices));
        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex("Disconnected Mic", devices));
        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex("Any", []));
    }

    [Fact]
    public void DisplayMonitorHelper_ResolveMonitor_MatchesByNameAndFallsBackToPrimary()
    {
        IReadOnlyList<DisplayMonitorInfo> monitors =
        [
            new(@"\\.\DISPLAY1", "Монитор 1", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), false),
            new(@"\\.\DISPLAY2", "Монитор 2 [Основной]", new Rect(1920, 0, 2560, 1440), new Rect(1920, 0, 2560, 1400), true)
        ];

        var byName = DisplayMonitorHelper.ResolveMonitor(@"\\.\display1", monitors);
        Assert.Equal(@"\\.\DISPLAY1", byName.DeviceName);

        var primaryFallback = DisplayMonitorHelper.ResolveMonitor(@"\\.\DISPLAY99", monitors);
        Assert.Equal(@"\\.\DISPLAY2", primaryFallback.DeviceName);

        var defaultPrimary = DisplayMonitorHelper.ResolveMonitor(null, monitors);
        Assert.Equal(@"\\.\DISPLAY2", defaultPrimary.DeviceName);
    }

    [Fact]
    public void FullscreenAppDetector_IsRectCoveringMonitor_DetectsFullscreenAndWindowed()
    {
        Assert.True(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 1920, 1080, 0, 0, 1920, 1080));
        Assert.True(FullscreenAppDetector.IsRectCoveringMonitor(-1, -1, 1921, 1081, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(100, 100, 1280, 720, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 1920, 1040, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 0, 0, 0, 0, 0, 0));
    }
}
