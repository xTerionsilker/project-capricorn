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
    SoundService Sound { get; }
    SpeechBubbleService Bubble { get; }
    ScreenGlitchService ScreenGlitch { get; }
    bool HasPendingSelection { get; }

    void Initialize();
    Task CheckUsbDrivePresenceAsync();
    DisplayMonitorInfo GetSelectedMonitor();
    Rect? GetGlitchTargetBounds();
    void ResetWakeWord();
    void PrepareForShutdown();
    void ScheduleNextSelfReminder();
    void OpenSettingsWindow();
}
