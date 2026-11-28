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
    Sherpa = 2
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
    public bool AutoCheckUpdates { get; set; } = true;
    public string? SkippedUpdateVersion { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    public string? MicrophoneDeviceName { get; set; }
    public string? SelectedMonitorDeviceName { get; set; }
    public bool EffectsOnSelectedMonitorOnly { get; set; }
}
