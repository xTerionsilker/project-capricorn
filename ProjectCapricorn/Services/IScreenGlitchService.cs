using System;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт окна-оверлея экранных глитчей для изоляции сервиса от WPF Views.
/// </summary>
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
        bool includeTearLines);
}

/// <summary>
/// Сервис управления полноэкранными глитчами и их кратковременными всплесками.
/// </summary>
public interface IScreenGlitchService : IDisposable
{
    void SetTargetMonitorBounds(ScreenBounds? bounds);
    void SetSuppressed(bool suppressed);
    /// <summary>Подавляет глитчи на время режима «Фокус».</summary>
    /// <param name="active">Активен ли режим фокуса.</param>
    void SetFocusModeActive(bool active);
    void SetLevel(ScreenGlitchLevel level);
    void TriggerBurst(ScreenGlitchLevel burstLevel, int durationMs);
}
