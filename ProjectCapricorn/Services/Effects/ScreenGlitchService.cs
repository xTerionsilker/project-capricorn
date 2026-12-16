using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Windows;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed class ScreenGlitchService : IScreenGlitchService
{
    // Постоянный (ambient) глитч рисуется короткими бёрстами с паузами: непрерывная
    // перерисовка полноэкранного оверлея на 20–30 fps съедала заметно больше ресурсов,
    // чем сам эффект. Бёрсты по событиям (TriggerBurst) по-прежнему идут непрерывно.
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
        int BurstMinFrames,
        int BurstMaxFrames,
        int PauseMinMs,
        int PauseMaxMs);

    private static readonly FrozenDictionary<ScreenGlitchLevel, GlitchProfile> Profiles =
        new Dictionary<ScreenGlitchLevel, GlitchProfile>
    {
        [ScreenGlitchLevel.Weak] = new(1, 3, 0.18, 8, 0.12, 0.28, false, 30, 48, 2, 5, 4000, 9000),
        [ScreenGlitchLevel.Medium] = new(3, 6, 0.34, 14, 0.16, 0.38, true, 24, 38, 4, 8, 2500, 6000),
        [ScreenGlitchLevel.Strong] = new(6, 11, 0.56, 24, 0.20, 0.48, true, 20, 32, 6, 12, 1500, 4000),
        [ScreenGlitchLevel.Horrible] = new(10, 18, 0.88, 38, 0.24, 0.58, true, 16, 26, 8, 16, 800, 2000)
    }.ToFrozenDictionary();

    private readonly IUiTimer _timer;
    private readonly IUiTimer _burstTimer;
    private readonly Func<IScreenGlitchOverlay> _overlayFactory;
    private readonly Random _rand = new();
    private IScreenGlitchOverlay? _overlay;
    private ScreenGlitchLevel _baseLevel = ScreenGlitchLevel.Off;
    private ScreenGlitchLevel _currentLevel = ScreenGlitchLevel.Off;
    private ScreenGlitchLevel? _burstLevel;
    private Point? _burstOriginDip;
    private double _burstRadiusDip;
    private ScreenBounds? _targetMonitorBounds;
    private int _ambientFramesLeft;
    private bool _isSuppressed;
    private bool _isFocusModeActive;
    private bool _disposed;

    private static bool IsReducedMotion => !SystemParameters.ClientAreaAnimation;

    public ScreenGlitchService(IUiDispatcher dispatcher, Func<IScreenGlitchOverlay> overlayFactory)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        _overlayFactory = overlayFactory ?? throw new ArgumentNullException(nameof(overlayFactory));
        _timer = dispatcher.CreateTimer();
        _burstTimer = dispatcher.CreateTimer();
        _timer.Tick += Timer_Tick;
        _burstTimer.Tick += BurstTimer_Tick;
    }

    public void SetTargetMonitorBounds(ScreenBounds? bounds)
    {
        if (_disposed) return;
        _targetMonitorBounds = bounds;
        _overlay?.SyncBounds(_targetMonitorBounds);
    }

    public void SetSuppressed(bool suppressed)
    {
        if (_disposed || _isSuppressed == suppressed) return;
        _isSuppressed = suppressed;
        if (suppressed)
        {
            _burstTimer.Stop();
            _burstLevel = null;
            _burstOriginDip = null;
            _burstRadiusDip = 0;
        }
        ApplyEffectiveLevel();
    }

    public void SetFocusModeActive(bool active)
    {
        if (_disposed || _isFocusModeActive == active) return;
        _isFocusModeActive = active;
        if (active)
        {
            _burstTimer.Stop();
            _burstLevel = null;
            _burstOriginDip = null;
            _burstRadiusDip = 0;
        }
        ApplyEffectiveLevel();
    }

    public void SetLevel(ScreenGlitchLevel level)
    {
        if (_disposed) return;
        _baseLevel = level;
        if (level == ScreenGlitchLevel.Off)
        {
            _burstTimer.Stop();
            _burstLevel = null;
        }
        ApplyEffectiveLevel();
    }

    public void TriggerBurst(ScreenGlitchLevel burstLevel, int durationMs, Point? originDip = null, double radiusDip = 0)
    {
        if (_disposed || _isFocusModeActive || _baseLevel == ScreenGlitchLevel.Off || burstLevel == ScreenGlitchLevel.Off || durationMs <= 0)
        {
            return;
        }

        _burstLevel = (ScreenGlitchLevel)Math.Max((int)_baseLevel, (int)burstLevel);
        _burstOriginDip = originDip;
        _burstRadiusDip = originDip.HasValue ? radiusDip : 0;
        _burstTimer.Stop();
        _burstTimer.Interval = TimeSpan.FromMilliseconds(durationMs);
        _burstTimer.Start();
        ApplyEffectiveLevel();
    }

    private void ApplyEffectiveLevel()
    {
        var effective = _burstLevel ?? _baseLevel;
        _currentLevel = effective;
        _timer.Stop();

        if (_isSuppressed || _isFocusModeActive || IsReducedMotion || effective == ScreenGlitchLevel.Off || !Profiles.TryGetValue(effective, out var profile))
        {
            _ambientFramesLeft = 0;
            CloseOverlay();
            return;
        }

        EnsureOverlay();
        if (_burstLevel.HasValue)
        {
            RenderFrame(profile);
        }
        else
        {
            _ambientFramesLeft = _rand.Next(profile.BurstMinFrames, profile.BurstMaxFrames + 1);
            RenderAmbientFrame(profile);
        }
        _timer.Start();
    }

    private void BurstTimer_Tick(object? sender, EventArgs e)
    {
        _burstTimer.Stop();
        _burstLevel = null;
        _burstOriginDip = null;
        _burstRadiusDip = 0;
        if (!_disposed) ApplyEffectiveLevel();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _burstTimer.Stop();
        _timer.Dispose();
        _burstTimer.Dispose();
        CloseOverlay();
    }

    private void EnsureOverlay()
    {
        if (_overlay != null) return;
        _overlay = _overlayFactory();
        _overlay.SyncBounds(_targetMonitorBounds);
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
        if (IsReducedMotion)
        {
            _timer.Stop();
            CloseOverlay();
            return;
        }

        if (_disposed || _isSuppressed || _isFocusModeActive || _currentLevel == ScreenGlitchLevel.Off || !Profiles.TryGetValue(_currentLevel, out var profile))
        {
            _timer.Stop();
            return;
        }

        if (_burstLevel.HasValue)
        {
            RenderFrame(profile);
            return;
        }

        if (_ambientFramesLeft <= 0)
        {
            // Пауза между бёрстами истекла — начинаем новый короткий бёрст.
            _ambientFramesLeft = _rand.Next(profile.BurstMinFrames, profile.BurstMaxFrames + 1);
        }

        RenderAmbientFrame(profile);
    }

    private void RenderAmbientFrame(GlitchProfile profile)
    {
        RenderFrame(profile);
        _ambientFramesLeft--;
        if (_ambientFramesLeft > 0) return;

        // Бёрст закончился: прячем артефакты и уходим в паузу вместо непрерывной отрисовки.
        // Оверлей не закрываем — пересоздавать окно ради каждого бёрста дороже, чем держать пустое.
        _overlay?.ClearArtifacts();
        _timer.Interval = TimeSpan.FromMilliseconds(_rand.Next(profile.PauseMinMs, profile.PauseMaxMs + 1));
    }

    private void RenderFrame(GlitchProfile profile)
    {
        if (_overlay == null) return;
        // Границы синхронизируются при создании оверлея и в SetTargetMonitorBounds;
        // на каждый кадр это лишь дёргало layout полноэкранного окна.
        _overlay.RenderArtifacts(
            profile.MinCount,
            profile.MaxCount,
            profile.MaxWidthRatio,
            profile.MaxHeightPx,
            profile.MinOpacity,
            profile.MaxOpacity,
            profile.IncludeTearLines,
            _burstLevel.HasValue ? _burstOriginDip : null,
            _burstLevel.HasValue ? _burstRadiusDip : 0);

        _timer.Interval = TimeSpan.FromMilliseconds(_rand.Next(profile.MinFrameMs, profile.MaxFrameMs + 1));
    }
}
