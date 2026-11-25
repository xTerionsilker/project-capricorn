namespace ProjectCapricorn.Models;

public enum ScreenGlitchLevel
{
    Off = 0,
    Weak = 1,
    Medium = 2,
    Strong = 3,
    Horrible = 4
}

public class AppSettings
{
    public double ScalePercent { get; set; } = 100;
    public int IdleTimeoutSeconds { get; set; } = 5;
    public ScreenGlitchLevel ScreenGlitchLevel { get; set; } = ScreenGlitchLevel.Off;
}
