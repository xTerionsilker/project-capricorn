using System.Windows.Media;

namespace ProjectCapricorn.Constants;

public static class CapriPalette
{
    public static SolidColorBrush DeepVoid { get; } = CreateFrozen(0x04, 0x00, 0x14);
    public static SolidColorBrush GhostWhite { get; } = CreateFrozen(0xf7, 0xf7, 0xf7);
    public static SolidColorBrush ElectricBlue { get; } = CreateFrozen(0x28, 0x5f, 0xe0);
    public static SolidColorBrush NeonGreen { get; } = CreateFrozen(0x75, 0xfc, 0x7c);
    public static SolidColorBrush HazardRed { get; } = CreateFrozen(0xe8, 0x36, 0x4c);
    public static SolidColorBrush Ultraviolet { get; } = CreateFrozen(0x74, 0x38, 0xe5);

    public static SolidColorBrush MutedBlue { get; } = CreateFrozen(0x8f, 0xa8, 0xd6);
    public static SolidColorBrush IdleText { get; } = CreateFrozen(0x8c, 0x98, 0xb3);
    public static SolidColorBrush PanelDark { get; } = CreateFrozen(0x08, 0x02, 0x20);

    public static SolidColorBrush[] AllColors { get; } =
        [ElectricBlue, NeonGreen, HazardRed, GhostWhite, DeepVoid, Ultraviolet];

    public static SolidColorBrush[] AccentColors { get; } =
        [ElectricBlue, NeonGreen, HazardRed, GhostWhite, Ultraviolet];

    public static SolidColorBrush[] GlitchColors { get; } =
        [HazardRed, ElectricBlue, NeonGreen, GhostWhite, DeepVoid, Ultraviolet];

    public static SolidColorBrush CreateFrozen(byte r, byte g, byte b) =>
        CreateFrozen(0xFF, r, g, b);

    public static SolidColorBrush CreateFrozen(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
