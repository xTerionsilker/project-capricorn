using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ScreenGlitchServiceTests
{
    private sealed class FakeUiTimer : IUiTimer
    {
        public TimeSpan Interval { get; set; }
        public bool IsEnabled { get; private set; }
        public event EventHandler? Tick;
        public void Start() => IsEnabled = true;
        public void Stop() => IsEnabled = false;
        public void Fire() => Tick?.Invoke(this, EventArgs.Empty);
        public void Dispose() => Stop();
    }

    private sealed class FakeUiDispatcher : IUiDispatcher
    {
        public List<FakeUiTimer> Timers { get; } = [];
        public bool IsAvailable => true;
        public void Invoke(Action action) => action();
        public Task BeginInvoke(Action action) { action(); return Task.CompletedTask; }
        public IUiTimer CreateTimer()
        {
            var timer = new FakeUiTimer();
            Timers.Add(timer);
            return timer;
        }
    }

    private sealed class FakeGlitchOverlay : IScreenGlitchOverlay
    {
        public bool Shown { get; private set; }
        public bool Closed { get; private set; }
        public int RenderCount { get; private set; }
        public ScreenBounds? LastBounds { get; private set; }

        public void SyncBounds(ScreenBounds? targetMonitorBounds = null) => LastBounds = targetMonitorBounds;
        public void Show() => Shown = true;
        public void ClearArtifacts() { }
        public void Close() => Closed = true;
        public void RenderArtifacts(int minCount, int maxCount, double maxWidthRatio, int maxHeightPx,
            double minOpacity, double maxOpacity, bool includeTearLines) => RenderCount++;
    }

    [Fact]
    public void SetLevel_And_Suppress_ControlsOverlayWithoutWpf()
    {
        var dispatcher = new FakeUiDispatcher();
        var overlay = new FakeGlitchOverlay();
        using var service = new ScreenGlitchService(dispatcher, () => overlay);

        service.SetTargetMonitorBounds(new ScreenBounds(0, 0, 1920, 1080));
        service.SetLevel(ScreenGlitchLevel.Medium);

        Assert.True(overlay.Shown);
        Assert.Equal(1, overlay.RenderCount);
        Assert.Equal(new ScreenBounds(0, 0, 1920, 1080), overlay.LastBounds);

        service.SetSuppressed(true);
        Assert.True(overlay.Closed);
    }

    [Fact]
    public void TriggerBurst_EscalatesAndRestoresOnTimerFire()
    {
        var dispatcher = new FakeUiDispatcher();
        var overlay = new FakeGlitchOverlay();
        using var service = new ScreenGlitchService(dispatcher, () => overlay);

        service.SetLevel(ScreenGlitchLevel.Weak);
        service.TriggerBurst(ScreenGlitchLevel.Strong, 200);

        Assert.True(dispatcher.Timers[1].IsEnabled);
        dispatcher.Timers[1].Fire();
        Assert.False(dispatcher.Timers[1].IsEnabled);
        Assert.True(overlay.RenderCount >= 3);
    }
}
