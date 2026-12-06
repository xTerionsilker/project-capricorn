using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт главного окна персонажа для управления отображением и анимациями из координатора.
/// </summary>
public interface ICharacterView
{
    bool IsDeparted { get; }
    bool IsAnimating { get; }

    void AllowImmediateClose();
    void ShutdownWithAnimation();
    void ToggleOrBringCapri();
    void ResetIdleTimer();
    void ArriveWithLightning(
        string? arrivalMessage = null,
        string? header = null,
        string? status = null,
        int displaySeconds = 3,
        bool suppressDefaultArrivalMessage = false);
    void ApplyScale(double scalePercent);
    void SyncTrailOverlayBounds(ScreenBounds? bounds);
    void MoveToMonitorCenter(DisplayMonitorInfo monitor);
    void SetLowResourceMode(bool enabled);
    void SetEffectsSuppressed(bool suppressed);
    /// <summary>Показывает или скрывает дискретный HUD-индикатор режима фокуса.</summary>
    /// <param name="active">Активен ли режим фокуса.</param>
    void SetFocusModeIndicator(bool active);
}
