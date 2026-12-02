using System;
using System.Threading.Tasks;
using System.Windows;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт координатора приложения для взаимодействия со стороны главного окна.
/// </summary>
public interface IHudCoordinator : IDisposable
{
    AppSettings Settings { get; }
    ISoundPlayer Sound { get; }
    ISpeechBubblePresenter Bubble { get; }
    IScreenGlitchService ScreenGlitch { get; }
    bool HasPendingSelection { get; }

    void Initialize();
    Task CheckUsbDrivePresenceAsync();
    DisplayMonitorInfo GetSelectedMonitor();
    Rect? GetGlitchTargetBounds();
    void ResetWakeWord();
    void PrepareForShutdown();
    void ScheduleNextSelfReminder();
    void OpenSettingsWindow();
    void SetCharacterOnScreen(bool isOnScreen);
    void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight);
}
