using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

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
    Func<bool> GetAutoStartEnabled,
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
    MusicProvider MusicProvider,
    Action<MusicProvider> OnMusicProviderChanged,
    bool SelfReminderEnabled,
    int SelfReminderMinMinutes,
    int SelfReminderMaxMinutes,
    Action<bool, int, int> OnSelfReminderChanged,
    bool ResourceLimitEnabled,
    Action<bool> OnResourceLimitChanged,
    IReadOnlyList<SettingKeybind> Keybinds,
    Action<List<SettingKeybind>> OnKeybindsChanged,
    Func<IReadOnlyCollection<Guid>> GetFailedBindIds,
    Func<TimeSpan?> GetRemainingSelfReminderTime,
    Action OnPerformFullUninstall,
    string? UsbTriggerVolumeSerial,
    string? UsbTriggerDriveLabel,
    Func<IReadOnlyList<UsbDriveInfo>> GetRemovableDrives,
    Func<UsbDriveInfo?, bool> OnUsbTriggerSaved,
    bool FocusModeEnabled,
    Action<bool> OnFocusModeChanged,
    bool PerformanceIslandEnabled,
    Action<bool> OnPerformanceIslandChanged,
    IslandAnchors IslandAnchors,
    Action<IslandAnchors> OnIslandAnchorsChanged,
    Func<AppSettings> OnResetAllSettings,
    IUpdateService UpdateService,
    IExternalUrlOpenerService UrlOpener,
    IReadOnlyList<LaunchPreset> LaunchPresets,
    Action<List<LaunchPreset>> OnLaunchPresetsChanged,
    IDefenderExclusionService DefenderExclusion,
    IReminderService? Reminders = null,
    ICalendarService? Calendar = null,
    int InitialTabIndex = 0,
    bool VoiceFuzzyMatchingEnabled = true,
    Action<bool>? OnVoiceFuzzyMatchingChanged = null);

public interface IHudWindowHost
{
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
        IExternalUrlOpenerService urlOpener,
        ISoundPlayer soundService,
        Action<string> onSkipVersion,
        Action onBeforeRestart);

    void ShowPowerTransitionOverlay(
        ScreenBounds? targetBounds,
        SystemPowerAction action,
        ISoundPlayer soundService,
        Action performPowerOperation);

    void ShowFirstRunIntrusionOverlay(
        ScreenBounds? targetBounds,
        ISoundPlayer soundService,
        Action onGlitchBurst,
        Action onCompleted);

    void ShowReminderAlert(
        PlannerAlert alert,
        ISoundPlayer? soundService,
        Action onAcknowledge,
        Action<TimeSpan> onSnooze,
        Action? onOpenPlanner);

    void CloseReminderAlert();

    void CloseAllSecondaryWindows(bool includeSettingsAndTerminal = true);
}
