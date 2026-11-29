using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace ProjectCapricorn;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private static readonly SolidColorBrush OpaqueWindowBrush = CreateFrozenBrush(0xFF, 0x04, 0x00, 0x14);
    private static readonly SolidColorBrush TransparentWindowBrush = CreateFrozenBrush(0xA6, 0x04, 0x00, 0x14);
    private static readonly SolidColorBrush OpaquePanelBrush = CreateFrozenBrush(0xFF, 0x08, 0x02, 0x20);
    private static readonly SolidColorBrush TransparentPanelBrush = CreateFrozenBrush(0x8C, 0x08, 0x02, 0x20);

    public static string AppVersion { get; } = GetAppVersion();

    public static void ApplyTransparency(bool islandsTransparent, bool windowsTransparent)
    {
        if (Current is null) return;

        Current.Resources["IslandBackgroundBrush"] = islandsTransparent ? TransparentWindowBrush : OpaqueWindowBrush;
        Current.Resources["HudWindowBackgroundBrush"] = windowsTransparent ? TransparentWindowBrush : OpaqueWindowBrush;
        Current.Resources["HudPanelBackgroundBrush"] = windowsTransparent ? TransparentPanelBrush : OpaquePanelBrush;
    }

    private static SolidColorBrush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }

    private static string GetAppVersion()
    {
        var raw = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return "1.0.0-devbuild";
        }

        int plusIndex = raw.IndexOf('+');
        return plusIndex >= 0 ? raw[..plusIndex] : raw;
    }
}

