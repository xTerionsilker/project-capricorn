using System;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SpeechBubbleServiceTests
{
    [Fact]
    public void TryReserveDisplay_PreventsLowerPriorityFromOverwritingActiveCommand()
    {
        var service = new SpeechBubbleService();
        DateTimeOffset t0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        Assert.True(service.TryReserveDisplay(SpeechBubblePriority.Command, 4, t0));
        Assert.True(service.HasActivePriorityMessage(t0.AddSeconds(2)));

        Assert.False(service.TryReserveDisplay(SpeechBubblePriority.Ambient, 3, t0.AddSeconds(1)));
        Assert.False(service.TryReserveDisplay(SpeechBubblePriority.Normal, 3, t0.AddSeconds(2)));

        Assert.True(service.TryReserveDisplay(SpeechBubblePriority.Command, 5, t0.AddSeconds(2)));
        Assert.True(service.TryReserveDisplay(SpeechBubblePriority.Ambient, 3, t0.AddSeconds(8)));
        Assert.False(service.HasActivePriorityMessage(t0.AddSeconds(9)));
    }

    [Fact]
    public void ClearActiveDisplayState_AllowsImmediateAmbientMessage()
    {
        var service = new SpeechBubbleService();
        DateTimeOffset t0 = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        Assert.True(service.TryReserveDisplay(SpeechBubblePriority.Command, 10, t0));
        service.ClearActiveDisplayState();

        Assert.False(service.HasActivePriorityMessage(t0.AddSeconds(1)));
        Assert.True(service.TryReserveDisplay(SpeechBubblePriority.Ambient, 3, t0.AddSeconds(1)));
    }
}
