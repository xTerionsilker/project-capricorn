using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class PollIntervalCalculatorTests
{
    [Fact]
    public void Calculate_NormalPlaying_UsesFastMediaAndBaselineIntervals()
    {
        PollIntervals intervals = PollIntervals.Calculate(resourceLimit: false, fullscreenActive: false, MusicPollState.Playing);

        Assert.Equal(TimeSpan.FromSeconds(2), intervals.Media);
        Assert.Equal(TimeSpan.FromSeconds(60), intervals.Battery);
        Assert.Equal(TimeSpan.FromSeconds(2), intervals.Performance);
        Assert.Equal(TimeSpan.FromSeconds(2), intervals.FullscreenCheck);
        Assert.Equal(TimeSpan.FromSeconds(3), intervals.UsbWatch);
        Assert.Equal(TimeSpan.FromSeconds(60), intervals.PlannerRecheckMax);
    }

    [Fact]
    public void Calculate_NormalIdleMedia_PollsRarelyBecauseEventsCoverChanges()
    {
        PollIntervals intervals = PollIntervals.Calculate(resourceLimit: false, fullscreenActive: false, MusicPollState.Idle);

        Assert.Equal(TimeSpan.FromSeconds(30), intervals.Media);
    }

    [Fact]
    public void Calculate_FullscreenPlaying_SlowsMediaBatteryAndPerformance()
    {
        PollIntervals intervals = PollIntervals.Calculate(resourceLimit: false, fullscreenActive: true, MusicPollState.Playing);

        Assert.Equal(TimeSpan.FromSeconds(5), intervals.Media);
        Assert.Equal(TimeSpan.FromSeconds(120), intervals.Battery);
        Assert.Equal(TimeSpan.FromSeconds(5), intervals.Performance);
        Assert.Equal(TimeSpan.FromSeconds(2), intervals.FullscreenCheck);
    }

    [Fact]
    public void Calculate_ResourceLimitEverythingIsSlowerOrEqualToNormal()
    {
        PollIntervals normalPlaying = PollIntervals.Calculate(false, false, MusicPollState.Playing);
        PollIntervals normalIdle = PollIntervals.Calculate(false, false, MusicPollState.Idle);
        PollIntervals limitedPlaying = PollIntervals.Calculate(true, false, MusicPollState.Playing);
        PollIntervals limitedIdle = PollIntervals.Calculate(true, false, MusicPollState.Idle);
        PollIntervals limitedFullscreen = PollIntervals.Calculate(true, true, MusicPollState.Playing);

        Assert.Equal(TimeSpan.FromSeconds(10), limitedPlaying.Media);
        Assert.Equal(TimeSpan.FromSeconds(60), limitedIdle.Media);
        Assert.Equal(TimeSpan.FromSeconds(300), limitedPlaying.Battery);
        Assert.Equal(TimeSpan.FromSeconds(20), limitedPlaying.Performance);
        Assert.Equal(TimeSpan.FromSeconds(10), limitedPlaying.FullscreenCheck);
        Assert.Equal(TimeSpan.FromSeconds(30), limitedPlaying.UsbWatch);
        Assert.Equal(TimeSpan.FromMinutes(5), limitedPlaying.PlannerRecheckMax);

        Assert.True(limitedPlaying.Media >= normalPlaying.Media);
        Assert.True(limitedPlaying.Battery >= normalPlaying.Battery);
        Assert.True(limitedPlaying.Performance >= normalPlaying.Performance);
        Assert.True(limitedIdle.Media >= normalIdle.Media);
        // Жёсткий режим не зависит от полноэкранного подавления.
        Assert.Equal(limitedPlaying, limitedFullscreen);
    }
}
