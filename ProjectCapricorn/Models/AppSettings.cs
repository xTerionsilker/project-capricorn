using System.Windows.Input;

namespace ProjectCapricorn.Models;

public enum ScreenGlitchLevel
{
    Off = 0,
    Weak = 1,
    Medium = 2,
    Strong = 3,
    Horrible = 4
}

public enum SpeechRecognitionEngine
{
    Sherpa = 0,
    GigaAM = 1
}

public enum MusicProvider
{
    Spotify = 0
}

public class AppSettings
{
    public double ScalePercent { get; set; } = 100;
    public int IdleTimeoutSeconds { get; set; } = 5;
    public ScreenGlitchLevel ScreenGlitchLevel { get; set; } = ScreenGlitchLevel.Weak;
    public SpeechRecognitionEngine SpeechEngine { get; set; } = SpeechRecognitionEngine.GigaAM;
    public bool VoiceFuzzyMatchingEnabled { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public double SoundVolume { get; set; } = 0.3;
    public bool DiscordRpcEnabled { get; set; } = true;
    public bool DiscordShowTrack { get; set; } = true;
    public bool DiscordShowTimestamps { get; set; } = true;
    public bool DiscordShowSpeechEngine { get; set; } = true;
    public bool DiscordShowVersion { get; set; } = true;
    public bool DiscordShowDownloadButton { get; set; } = true;
    public bool DiscordShowAssets { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    public bool AutoDownloadUpdates { get; set; } = true;
    public string? SkippedUpdateVersion { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    public string? MicrophoneDeviceName { get; set; }
    public double MicrophoneGain { get; set; } = 1.0;
    public string? SelectedMonitorDeviceName { get; set; }
    public bool EffectsOnSelectedMonitorOnly { get; set; }
    public bool MusicIslandEnabled { get; set; } = true;
    public IslandAnchor MusicIslandAnchor { get; set; } = IslandAnchor.TopCenter;
    public MusicProvider MusicProvider { get; set; } = MusicProvider.Spotify;
    public bool BatteryIslandEnabled { get; set; } = true;
    public IslandAnchor BatteryIslandAnchor { get; set; } = IslandAnchor.TopRight;
    public int BatteryLowThresholdPercent { get; set; } = 20;
    public bool PerformanceIslandEnabled { get; set; } = true;
    public IslandAnchor PerformanceIslandAnchor { get; set; } = IslandAnchor.TopLeft;
    public bool SelfReminderEnabled { get; set; } = true;
    public int SelfReminderMinMinutes { get; set; } = 10;
    public int SelfReminderMaxMinutes { get; set; } = 30;
    public bool FocusModeEnabled { get; set; }
    public bool ResourceLimitEnabled { get; set; }
    public bool FirstRunCompleted { get; set; }
    public string? UsbTriggerVolumeSerial { get; set; }
    public string? UsbTriggerDriveLabel { get; set; }
    public List<LaunchPreset> LaunchPresets { get; set; } =
    [
        new LaunchPreset { Name = "Хикка", Applications = ["спотифай", "дискорд", "стим", "телеграм"] },
        new LaunchPreset { Name = "Тыж программист", Applications = ["вс код", "спотифай", "браузер"] }
    ];
    public List<SettingKeybind> Keybinds { get; set; } =
    [
        new SettingKeybind { Setting = BindableSetting.ResourceLimit, Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.Space },
        new SettingKeybind { Setting = BindableSetting.DiscordRpc, Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.A },
        new SettingKeybind { Setting = BindableSetting.FocusMode, Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.Z },
        new SettingKeybind { Setting = BindableSetting.OpenPlanner, Modifiers = ModifierKeys.Control | ModifierKeys.Alt, Key = Key.P }
    ];
}

public readonly record struct DiscordPresenceOptions(
    bool ShowTrack,
    bool ShowTimestamps,
    bool ShowSpeechEngine,
    bool ShowVersion,
    bool ShowDownloadButton,
    bool ShowAssets)
{
    public DiscordPresenceOptions()
        : this(true, true, true, true, true, true)
    {
    }

    public static DiscordPresenceOptions FromSettings(AppSettings settings) => new(
        settings.DiscordShowTrack,
        settings.DiscordShowTimestamps,
        settings.DiscordShowSpeechEngine,
        settings.DiscordShowVersion,
        settings.DiscordShowDownloadButton,
        settings.DiscordShowAssets);
}

