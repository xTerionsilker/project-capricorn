using System;
using System.Collections.Generic;
using System.Windows.Threading;
using ProjectCapricorn.Models;
using ProjectCapricorn.Views;

namespace ProjectCapricorn.Services;

public sealed class ScreenGlitchService : IDisposable
{
    private sealed record GlitchProfile(
        int MinCount,
        int MaxCount,
        double MaxWidthRatio,
        int MaxHeightPx,
        double MinOpacity,
        double MaxOpacity,
        bool IncludeTearLines,
        int MinFrameMs,
        int MaxFrameMs,
        int MinFramesPerBurst,
        int MaxFramesPerBurst,
        int MinPauseMs,
        int MaxPauseMs);

    private static readonly Dictionary<ScreenGlitchLevel, GlitchProfile> Profiles = new()
    {
        [ScreenGlitchLevel.Weak] = new(1, 4, 0.16, 8, 0.10, 0.24, false, 28, 40, 2, 3, 1400, 3200),
        [ScreenGlitchLevel.Medium] = new(3, 8, 0.30, 14, 0.14, 0.34, true, 24, 35, 3, 5, 600, 1600),
        [ScreenGlitchLevel.Strong] = new(7, 15, 0.52, 24, 0.18, 0.44, true, 20, 30, 4, 7, 180, 600),
        [ScreenGlitchLevel.Horrible] = new(14, 28, 0.85, 38, 0.22, 0.54, true, 16, 26, 5, 10, 25, 120)
    };

    private readonly DispatcherTimer _timer = new();
    private readonly Random _rand = new();
    private ScreenGlitchOverlayWindow? _overlay;
    private ScreenGlitchLevel _currentLevel = ScreenGlitchLevel.Off;
    private int _remainingBurstFrames;
    private bool _disposed;

    public ScreenGlitchService()
    {
        _timer.Tick += Timer_Tick;
    }

    public void SetLevel(ScreenGlitchLevel level)
    {
        if (_disposed) return;
        _currentLevel = level;
        _timer.Stop();
        _remainingBurstFrames = 0;

        if (level == ScreenGlitchLevel.Off || !Profiles.TryGetValue(level, out var profile))
        {
            CloseOverlay();
            return;
        }

        EnsureOverlay();
        StartBurst(profile);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        CloseOverlay();
    }

    private void EnsureOverlay()
    {
        if (_overlay != null) return;
        _overlay = new ScreenGlitchOverlayWindow();
        _overlay.Show();
    }

    private void CloseOverlay()
    {
        if (_overlay == null) return;
        _overlay.ClearArtifacts();
        _overlay.Close();
        _overlay = null;
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        if (_disposed || _currentLevel == ScreenGlitchLevel.Off || !Profiles.TryGetValue(_currentLevel, out var profile))
        {
            _timer.Stop();
            return;
        }

        if (_remainingBurstFrames > 0)
        {
            RenderBurstFrame(profile);
            return;
        }

        if (_overlay?.HasArtifacts == true)
        {
            _overlay.ClearArtifacts();
            _timer.Interval = TimeSpan.FromMilliseconds(_rand.Next(profile.MinPauseMs, profile.MaxPauseMs + 1));
            return;
        }

        StartBurst(profile);
    }

    private void StartBurst(GlitchProfile profile)
    {
        if (_overlay == null) return;
        _overlay.SyncBounds();
        _remainingBurstFrames = _rand.Next(profile.MinFramesPerBurst, profile.MaxFramesPerBurst + 1);
        RenderBurstFrame(profile);
        _timer.Start();
    }

    private void RenderBurstFrame(GlitchProfile profile)
    {
        if (_overlay == null) return;
        _overlay.RenderArtifacts(
            profile.MinCount,
            profile.MaxCount,
            profile.MaxWidthRatio,
            profile.MaxHeightPx,
            profile.MinOpacity,
            profile.MaxOpacity,
            profile.IncludeTearLines);

        _remainingBurstFrames--;
        _timer.Interval = TimeSpan.FromMilliseconds(_rand.Next(profile.MinFrameMs, profile.MaxFrameMs + 1));
    }
}
