using System;
using System.Threading.Tasks;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IHudCoordinator : IDisposable
{
    AppSettings Settings { get; }
    ISoundPlayer Sound { get; }
    ISpeechBubblePresenter Bubble { get; }
    IScreenGlitchService ScreenGlitch { get; }
    bool HasPendingSelection { get; }

    void Initialize();
    void ShowFirstRunIntrusion();
    Task CheckUsbDrivePresenceAsync();
    DisplayMonitorInfo GetSelectedMonitor();
    ScreenBounds? GetGlitchTargetBounds();
    void ResetWakeWord();
    void PrepareForShutdown();
    void ScheduleNextSelfReminder();
    void OpenSettingsWindow();
    void SetCharacterOnScreen(bool isOnScreen);
    void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight);
}
