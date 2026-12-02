using System.Windows.Media;

namespace ProjectCapricorn.Constants;

/// <summary>
/// Замороженные кисти фирменной палитры Project Capricorn и общих оттенков HUD.
/// </summary>
public static class CapriPalette
{
    public static SolidColorBrush DeepVoid { get; } = CreateFrozen(0x04, 0x00, 0x14);
    public static SolidColorBrush GhostWhite { get; } = CreateFrozen(0xf0, 0xf1, 0xf5);
    public static SolidColorBrush ElectricBlue { get; } = CreateFrozen(0x42, 0x80, 0xf1);
    public static SolidColorBrush NeonGreen { get; } = CreateFrozen(0x0f, 0xff, 0x55);
    public static SolidColorBrush HazardRed { get; } = CreateFrozen(0xfe, 0x09, 0x2b);

    public static SolidColorBrush MutedBlue { get; } = CreateFrozen(0x8f, 0xa8, 0xd6);
    public static SolidColorBrush IdleText { get; } = CreateFrozen(0x8c, 0x98, 0xb3);
    public static SolidColorBrush PanelDark { get; } = CreateFrozen(0x08, 0x02, 0x20);

    public static SolidColorBrush OpaqueWindowBg { get; } = CreateFrozen(0xFF, 0x04, 0x00, 0x14);
    public static SolidColorBrush TransparentWindowBg { get; } = CreateFrozen(0xA6, 0x04, 0x00, 0x14);
    public static SolidColorBrush OpaquePanelBg { get; } = CreateFrozen(0xFF, 0x08, 0x02, 0x20);
    public static SolidColorBrush TransparentPanelBg { get; } = CreateFrozen(0x8C, 0x08, 0x02, 0x20);

    public static SolidColorBrush[] AllColors { get; } =
        [ElectricBlue, NeonGreen, HazardRed, GhostWhite, DeepVoid];

    public static SolidColorBrush[] AccentColors { get; } =
        [ElectricBlue, NeonGreen, HazardRed, GhostWhite];

    public static SolidColorBrush[] GlitchColors { get; } =
        [HazardRed, ElectricBlue, NeonGreen, GhostWhite, DeepVoid];

    public static SolidColorBrush CreateFrozen(byte r, byte g, byte b) =>
        CreateFrozen(0xFF, r, g, b);

    public static SolidColorBrush CreateFrozen(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
