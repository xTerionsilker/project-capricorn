using System;
using System.Windows;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IScreenGlitchOverlay
{
    void SyncBounds(ScreenBounds? targetMonitorBounds = null);
    void Show();
    void ClearArtifacts();
    void Close();
    void RenderArtifacts(
        int minCount,
        int maxCount,
        double maxWidthRatio,
        int maxHeightPx,
        double minOpacity,
        double maxOpacity,
        bool includeTearLines,
        Point? focusDip = null,
        double focusRadiusDip = 0);
}

public interface IScreenGlitchService : IDisposable
{
    void SetTargetMonitorBounds(ScreenBounds? bounds);
    void SetSuppressed(bool suppressed);
    void SetFocusModeActive(bool active);
    void SetLevel(ScreenGlitchLevel level);
    void TriggerBurst(ScreenGlitchLevel burstLevel, int durationMs, Point? originDip = null, double radiusDip = 0);
}
