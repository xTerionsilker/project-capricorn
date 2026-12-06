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
    Vosk = 0,
    Whisper = 1,
    Sherpa = 2,
    GigaAM = 3
}

public enum MusicProvider
{
    Spotify = 0,
    YouTubeMusic = 1
}

public class AppSettings
{
    public double ScalePercent { get; set; } = 100;
    public int IdleTimeoutSeconds { get; set; } = 5;
    public ScreenGlitchLevel ScreenGlitchLevel { get; set; } = ScreenGlitchLevel.Off;
    public SpeechRecognitionEngine SpeechEngine { get; set; } = SpeechRecognitionEngine.Vosk;
    public bool SoundEnabled { get; set; } = true;
    public double SoundVolume { get; set; } = 0.7;
    public bool DiscordRpcEnabled { get; set; } = true;
    public bool DiscordShowTrack { get; set; } = true;
    public bool DiscordShowTimestamps { get; set; } = true;
    public bool DiscordShowSpeechEngine { get; set; } = true;
    public bool DiscordShowVersion { get; set; } = true;
    public bool DiscordShowDownloadButton { get; set; } = true;
    public bool DiscordShowAssets { get; set; } = true;
    public bool AutoCheckUpdates { get; set; } = true;
    /// <summary>Тихо скачивать и устанавливать найденное обновление без окна подтверждения.</summary>
    public bool AutoDownloadUpdates { get; set; }
    public string? SkippedUpdateVersion { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    public string? MicrophoneDeviceName { get; set; }
    public double MicrophoneGain { get; set; } = 1.0;
    public bool TtsEnabled { get; set; } = true;
    public string? TtsVoiceId { get; set; }
    /// <summary>Скорость речи Капри в процентах (100 — обычная).</summary>
    public int TtsRatePercent { get; set; } = 125;
    public string? SelectedMonitorDeviceName { get; set; }
    public bool EffectsOnSelectedMonitorOnly { get; set; }
    public bool MusicIslandEnabled { get; set; } = true;
    /// <summary>Точка крепления музыкального островка к рабочей области монитора.</summary>
    public IslandAnchor MusicIslandAnchor { get; set; } = IslandAnchor.TopRight;
    public MusicProvider MusicProvider { get; set; } = MusicProvider.Spotify;
    public bool BatteryIslandEnabled { get; set; } = true;
    /// <summary>Точка крепления островка заряда Bluetooth-устройств.</summary>
    public IslandAnchor BatteryIslandAnchor { get; set; } = IslandAnchor.TopRight;
    public int BatteryLowThresholdPercent { get; set; } = 20;
    public bool PerformanceIslandEnabled { get; set; } = true;
    /// <summary>Точка крепления островка телеметрии.</summary>
    public IslandAnchor PerformanceIslandAnchor { get; set; } = IslandAnchor.TopRight;
    public bool IslandsTransparent { get; set; }
    public bool WindowsTransparent { get; set; }
    public bool SelfReminderEnabled { get; set; } = true;
    public int SelfReminderMinMinutes { get; set; } = 10;
    public int SelfReminderMaxMinutes { get; set; } = 30;
    public bool FocusModeEnabled { get; set; }
    public bool PranksEnabled { get; set; } = true;
    public bool PrankMouseInversionEnabled { get; set; } = true;
    public bool PrankScreenFlipEnabled { get; set; } = true;
    public bool PrankDisableTaskManagerEnabled { get; set; } = true;
    public bool PrankWinlockerEnabled { get; set; } = true;
    public bool PrankKeyboardLockEnabled { get; set; } = true;
    public bool PrankCrashSpotifyEnabled { get; set; } = true;
    public bool PrankCrashSteamEnabled { get; set; } = true;
    public bool PrankDisconnectInternetEnabled { get; set; } = true;
    public bool PrankMuteSoundEnabled { get; set; } = true;
    public bool PrankCrashDiscordEnabled { get; set; } = true;
    public bool PrankCrashBrowserEnabled { get; set; } = true;
    public bool PrankFakeSystemErrorsEnabled { get; set; } = true;
    public bool PrankMouseLockEnabled { get; set; } = true;
    public bool PrankBrowserSearchEnabled { get; set; } = true;
    public bool PrankKeyboardLayoutEnabled { get; set; } = true;
    public bool ResourceLimitEnabled { get; set; }
    public string? UsbTriggerVolumeSerial { get; set; }
    public string? UsbTriggerDriveLabel { get; set; }
    public List<SettingKeybind> Keybinds { get; set; } = [];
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

public readonly record struct PrankOptions(
    bool Enabled,
    bool MouseInversionEnabled,
    bool ScreenFlipEnabled,
    bool DisableTaskManagerEnabled,
    bool WinlockerEnabled,
    bool KeyboardLockEnabled = true,
    bool CrashSpotifyEnabled = true,
    bool CrashSteamEnabled = true,
    bool DisconnectInternetEnabled = true,
    bool MuteSoundEnabled = true,
    bool CrashDiscordEnabled = true,
    bool CrashBrowserEnabled = true,
    bool FakeSystemErrorsEnabled = true,
    bool MouseLockEnabled = true,
    bool BrowserSearchEnabled = true,
    bool KeyboardLayoutEnabled = true)
{
    public PrankOptions()
        : this(true, true, true, true, true)
    {
    }

    public static PrankOptions FromSettings(AppSettings settings) => new(
        settings.PranksEnabled,
        settings.PrankMouseInversionEnabled,
        settings.PrankScreenFlipEnabled,
        settings.PrankDisableTaskManagerEnabled,
        settings.PrankWinlockerEnabled,
        settings.PrankKeyboardLockEnabled,
        settings.PrankCrashSpotifyEnabled,
        settings.PrankCrashSteamEnabled,
        settings.PrankDisconnectInternetEnabled,
        settings.PrankMuteSoundEnabled,
        settings.PrankCrashDiscordEnabled,
        settings.PrankCrashBrowserEnabled,
        settings.PrankFakeSystemErrorsEnabled,
        settings.PrankMouseLockEnabled,
        settings.PrankBrowserSearchEnabled,
        settings.PrankKeyboardLayoutEnabled);
}
