using System.Windows;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт главного окна персонажа для управления отображением и анимациями из координатора.
/// </summary>
public interface ICharacterView
{
    bool IsDeparted { get; }
    bool IsAnimating { get; }

    void AttachHostServices(TrayIconService trayService, GlobalHotkeyService hotkeyService);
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
    void SyncTrailOverlayBounds(Rect? bounds);
    void MoveToMonitorCenter(DisplayMonitorInfo monitor);
    void SetLowResourceMode(bool enabled);
    void SetEffectsSuppressed(bool suppressed);
}
