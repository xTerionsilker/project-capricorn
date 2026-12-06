using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Параметры открытия окна настроек, передаваемые координатором в UI-оболочку.
/// </summary>
public sealed record SettingsWindowRequest(
    double ScalePercent,
    int IdleTimeoutSeconds,
    ScreenGlitchLevel GlitchLevel,
    SpeechRecognitionEngine SpeechEngine,
    bool SoundEnabled,
    double SoundVolume,
    bool DiscordRpcEnabled,
    Action<double> OnScaleChanged,
    Action<int> OnTimeoutChanged,
    Action<ScreenGlitchLevel> OnGlitchLevelChanged,
    Action<SpeechRecognitionEngine> OnSpeechEngineChanged,
    Action<bool, double> OnSoundSettingsChanged,
    Action<bool> OnDiscordRpcChanged,
    ISoundPlayer SoundService,
    bool AutoCheckUpdates,
    Action<bool> OnAutoCheckUpdatesChanged,
    bool AutoDownloadUpdates,
    Action<bool> OnAutoDownloadUpdatesChanged,
    Func<Task<string>> OnCheckUpdatesManual,
    string? MicrophoneDeviceName,
    Action<string?> OnMicrophoneChanged,
    double MicrophoneGain,
    Action<double> OnMicrophoneGainChanged,
    string? SelectedMonitorDeviceName,
    Action<string?> OnMonitorChanged,
    bool EffectsOnSelectedMonitorOnly,
    Action<bool> OnEffectsOnSelectedMonitorOnlyChanged,
    bool AutoStartEnabled,
    Func<bool, bool> OnAutoStartChanged,
    Action OnOpenCommandTerminal,
    Action OnShutdownApp,
    DiscordPresenceOptions DiscordOptions,
    Action<DiscordPresenceOptions> OnDiscordOptionsChanged,
    bool MusicIslandEnabled,
    Action<bool> OnMusicIslandChanged,
    bool BatteryIslandEnabled,
    int BatteryLowThresholdPercent,
    Action<bool, int> OnBatteryIslandChanged,
    bool IslandsTransparent,
    Action<bool> OnIslandsTransparentChanged,
    bool WindowsTransparent,
    Action<bool> OnWindowsTransparentChanged,
    MusicProvider MusicProvider,
    Action<MusicProvider> OnMusicProviderChanged,
    bool SelfReminderEnabled,
    int SelfReminderMinMinutes,
    int SelfReminderMaxMinutes,
    Action<bool, int, int> OnSelfReminderChanged,
    ICapriPrankService PrankService,
    bool ResourceLimitEnabled,
    Action<bool> OnResourceLimitChanged,
    IReadOnlyList<SettingKeybind> Keybinds,
    Action<List<SettingKeybind>> OnKeybindsChanged,
    Func<IReadOnlyCollection<Guid>> GetFailedBindIds,
    Func<TimeSpan?> GetRemainingSelfReminderTime,
    Action OnPerformFullUninstall,
    Func<CapriPrankType, bool> OnTriggerManualPrank,
    string? UsbTriggerVolumeSerial,
    string? UsbTriggerDriveLabel,
    Func<IReadOnlyList<UsbDriveInfo>> GetRemovableDrives,
    Func<UsbDriveInfo?, bool> OnUsbTriggerSaved,
    PrankOptions PrankOptions,
    Action<PrankOptions> OnPrankOptionsChanged,
    bool FocusModeEnabled,
    Action<bool> OnFocusModeChanged,
    bool PerformanceIslandEnabled,
    Action<bool> OnPerformanceIslandChanged,
    IslandAnchors IslandAnchors,
    Action<IslandAnchors> OnIslandAnchorsChanged,
    bool TtsEnabled,
    Action<bool> OnTtsChanged,
    IReadOnlyList<SpeechVoiceInfo> TtsVoices,
    string? TtsVoiceId,
    Action<string?> OnTtsVoiceChanged,
    int TtsRatePercent,
    Action<int> OnTtsRateChanged,
    Func<AppSettings> OnResetAllSettings);

/// <summary>
/// Порт UI-оболочки (WPF-окон и жизненного цикла приложения) для изоляции AppCoordinator от Views и App.
/// </summary>
public interface IHudWindowHost
{
    void ApplyTransparency(bool islandsTransparent, bool windowsTransparent);

    /// <summary>Применяет независимые точки крепления HUD-островков.</summary>
    /// <param name="anchors">Точки крепления music / battery / performance.</param>
    void ApplyIslandAnchors(IslandAnchors anchors);

    void ShutdownApplication();

    void EnsureMusicIslandCreated(IMusicMediaService musicService, ISoundPlayer soundService);
    void UpdateMusicIsland(MusicTrackInfo? track, string? monitorDeviceName);
    void UpdateMusicIslandPosition(string? monitorDeviceName);
    void HideMusicIsland();

    void EnsureBatteryIslandCreated();
    void UpdateBatteryIsland(IReadOnlyList<DeviceBatteryInfo> devices, string? monitorDeviceName);
    void UpdateBatteryIslandPosition(string? monitorDeviceName);
    void HideBatteryIsland();

    void EnsurePerformanceIslandCreated();
    void UpdatePerformanceIsland(PerformanceSnapshot snapshot, string? monitorDeviceName);
    void UpdatePerformanceIslandPosition(string? monitorDeviceName);
    void HidePerformanceIsland();

    void ShowTranscript(string engineLabel, (double Left, double Top, double Width, double Height)? anchor);
    void SetTranscriptText(string rawText);
    void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight);
    void HideTranscript();

    void ShowOrActivateSettingsWindow(SettingsWindowRequest request);
    void SyncSettingsWindowToggles(AppSettings settings);

    void ShowOrActivateTerminalWindow(Func<string, bool> onExecuteCommand, ISoundPlayer soundService);
    void AppendTerminalOutput(string text);

    void ShowOrActivateUpdateDialog(
        UpdateInfo updateInfo,
        IUpdateService updateService,
        ISoundPlayer soundService,
        Action<string> onSkipVersion,
        Action onBeforeRestart);

    void ShowWinlockerOverlays(
        string? monitorDeviceName,
        string? selectedMonitorDeviceName,
        bool effectsOnSelectedMonitorOnly,
        string expectedPassword,
        ISoundPlayer soundService,
        Action onUnlocked);
    void CloseWinlockerOverlays();

    void ShowPowerTransitionOverlay(
        ScreenBounds? targetBounds,
        SystemPowerAction action,
        ISoundPlayer soundService,
        Action performPowerOperation);

    void CloseAllSecondaryWindows(bool includeSettingsAndTerminal = true);
}
