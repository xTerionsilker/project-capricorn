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
        int MaxFrameMs);

    private static readonly Dictionary<ScreenGlitchLevel, GlitchProfile> Profiles = new()
    {
        [ScreenGlitchLevel.Weak] = new(1, 3, 0.18, 8, 0.12, 0.28, false, 30, 48),
        [ScreenGlitchLevel.Medium] = new(3, 6, 0.34, 14, 0.16, 0.38, true, 24, 38),
        [ScreenGlitchLevel.Strong] = new(6, 11, 0.56, 24, 0.20, 0.48, true, 20, 32),
        [ScreenGlitchLevel.Horrible] = new(10, 18, 0.88, 38, 0.24, 0.58, true, 16, 26)
    };

    private readonly DispatcherTimer _timer = new();
    private readonly Random _rand = new();
    private ScreenGlitchOverlayWindow? _overlay;
    private ScreenGlitchLevel _currentLevel = ScreenGlitchLevel.Off;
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

        if (level == ScreenGlitchLevel.Off || !Profiles.TryGetValue(level, out var profile))
        {
            CloseOverlay();
            return;
        }

        EnsureOverlay();
        RenderFrame(profile);
        _timer.Start();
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

        RenderFrame(profile);
    }

    private void RenderFrame(GlitchProfile profile)
    {
        if (_overlay == null) return;
        _overlay.SyncBounds();
        _overlay.RenderArtifacts(
            profile.MinCount,
            profile.MaxCount,
            profile.MaxWidthRatio,
            profile.MaxHeightPx,
            profile.MinOpacity,
            profile.MaxOpacity,
            profile.IncludeTearLines);

        _timer.Interval = TimeSpan.FromMilliseconds(_rand.Next(profile.MinFrameMs, profile.MaxFrameMs + 1));
    }
}
