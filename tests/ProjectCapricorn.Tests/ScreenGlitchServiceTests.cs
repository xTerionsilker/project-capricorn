using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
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
        public int ClearCount { get; private set; }
        public ScreenBounds? LastBounds { get; private set; }
        public Point? LastFocusDip { get; private set; }
        public double LastFocusRadiusDip { get; private set; }

        public void SyncBounds(ScreenBounds? targetMonitorBounds = null) => LastBounds = targetMonitorBounds;
        public void Show() => Shown = true;
        public void ClearArtifacts() => ClearCount++;
        public void Close() => Closed = true;
        public void RenderArtifacts(int minCount, int maxCount, double maxWidthRatio, int maxHeightPx,
            double minOpacity, double maxOpacity, bool includeTearLines, Point? focusDip = null, double focusRadiusDip = 0)
        {
            RenderCount++;
            LastFocusDip = focusDip;
            LastFocusRadiusDip = focusRadiusDip;
        }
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
    public void SetLevel_AmbientGlitchRunsBurstThenPausesInsteadOfRenderingContinuously()
    {
        var dispatcher = new FakeUiDispatcher();
        var overlay = new FakeGlitchOverlay();
        using var service = new ScreenGlitchService(dispatcher, () => overlay);

        service.SetLevel(ScreenGlitchLevel.Weak);
        Assert.Equal(1, overlay.RenderCount);

        // Burst у Weak — 2–5 кадров; после него сервис обязан очистить артефакты
        // и поставить паузу 4–9 секунд вместо следующего кадра через десятки мс.
        for (int i = 0; i < 10 && dispatcher.Timers[0].Interval < TimeSpan.FromSeconds(4); i++)
        {
            dispatcher.Timers[0].Fire();
        }

        Assert.True(overlay.ClearCount >= 1);
        Assert.True(dispatcher.Timers[0].Interval >= TimeSpan.FromSeconds(4));
        Assert.True(dispatcher.Timers[0].Interval <= TimeSpan.FromSeconds(9));

        // После паузы (файр таймера) начинается новый бёрст.
        int rendersAtPause = overlay.RenderCount;
        dispatcher.Timers[0].Fire();
        Assert.True(overlay.RenderCount > rendersAtPause);
    }

    [Fact]
    public void TriggerBurst_RendersContinuouslyUntilBurstTimerFires()
    {
        var dispatcher = new FakeUiDispatcher();
        var overlay = new FakeGlitchOverlay();
        using var service = new ScreenGlitchService(dispatcher, () => overlay);

        service.SetLevel(ScreenGlitchLevel.Weak);
        service.TriggerBurst(ScreenGlitchLevel.Strong, 60_000);

        int rendersBefore = overlay.RenderCount;
        dispatcher.Timers[0].Fire();
        dispatcher.Timers[0].Fire();
        dispatcher.Timers[0].Fire();

        Assert.Equal(rendersBefore + 3, overlay.RenderCount);
        // Никакой паузы внутри событийного бёрста быть не должно.
        Assert.True(dispatcher.Timers[0].Interval < TimeSpan.FromSeconds(1));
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

    [Fact]
    public void TriggerBurst_Localized_PassesFocusToOverlayAndClearsAfterBurst()
    {
        var dispatcher = new FakeUiDispatcher();
        var overlay = new FakeGlitchOverlay();
        using var service = new ScreenGlitchService(dispatcher, () => overlay);
        service.SetLevel(ScreenGlitchLevel.Weak);

        service.TriggerBurst(ScreenGlitchLevel.Strong, 200, new Point(500, 300), 240);

        Assert.Equal(new Point(500, 300), overlay.LastFocusDip);
        Assert.Equal(240, overlay.LastFocusRadiusDip);

        dispatcher.Timers[1].Fire();

        Assert.Null(overlay.LastFocusDip);
        Assert.Equal(0, overlay.LastFocusRadiusDip);
    }
}
