using System.Reflection;
using System.Windows;
using System.Windows.Media;
using ProjectCapricorn.Services;
using ProjectCapricorn.Views;

namespace RenderHarness;

internal static partial class Program
{
    private static T Field<T>(object obj, string name)
    {
        var field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException($"Field {name} not found on {obj.GetType().Name}");
        return (T)field.GetValue(obj)!;
    }

    private static void SeamOpenFrames()
    {
        var w = new CommandTerminalWindow(_ => true, Sound);
        w.Show();
        Pump(500);

        var translate = Field<TranslateTransform>(w, "WindowTranslate");
        var scale = Field<ScaleTransform>(w, "WindowScale");
        WindowAnimationHelper.PlaySeamOpen(w, translate, scale);

        Pump(70);
        Render(w, "seam-open-peak");
        Pump(300);
        Render(w, "seam-open-settled");
        w.Hide();
    }

    private static void SeamCloseFrames()
    {
        var w = new HelpWindow(Sound, new FakeUpdateService { Releases = SampleReleases() }, UrlOpener);
        w.Show();
        Pump(500);

        var translate = Field<TranslateTransform>(w, "WindowTranslate");
        var scale = Field<ScaleTransform>(w, "WindowScale");
        WindowAnimationHelper.PlaySeamClose(w, translate, scale, null, () => { });

        Pump(80);
        Render(w, "seam-close-peak");
        w.Hide();
    }

    private static void IslandBootFrames()
    {
        var w = new BatteryIslandWindow();
        w.UpdateDevices(
        [
            new DeviceBatteryInfo("Sony WH-1000XM5", DeviceCategory.Headphones, 72, false),
            new DeviceBatteryInfo("Keychron K8", DeviceCategory.Keyboard, 28, true)
        ], null);
        Pump(500);

        var translate = Field<TranslateTransform>(w, "WindowTranslate");
        var scale = Field<ScaleTransform>(w, "WindowScale");
        var content = Field<FrameworkElement>(w, "IslandContentClip");
        var frame = Field<FrameworkElement>(w, "IslandFrame");
        var spine = Field<ScaleTransform>(w, "SpineScale");

        WindowAnimationHelper.PlayIslandBoot(w, translate, scale, content, frame, spine);
        Pump(70);
        Render(w, "island-boot-peak");
        Pump(300);
        Render(w, "island-boot-settled");
        w.Hide();
    }

    private static void IslandShutdownFrames()
    {
        var w = new MusicIslandWindow(new FakeMusic(), Sound);
        w.UpdateTrack(new MusicTrackInfo("Artist", "Track", true, TimeSpan.FromSeconds(40), TimeSpan.FromMinutes(3)), null);
        Pump(500);

        var translate = Field<TranslateTransform>(w, "WindowTranslate");
        var scale = Field<ScaleTransform>(w, "WindowScale");
        var content = Field<FrameworkElement>(w, "IslandContentClip");
        var frame = Field<FrameworkElement>(w, "IslandFrame");
        var spine = Field<ScaleTransform>(w, "SpineScale");

        WindowAnimationHelper.PlayIslandShutdown(w, translate, scale, content, frame, spine, () => { });
        Pump(90);
        Render(w, "island-shutdown-peak");
        w.Hide();
    }

    private static void IslandHoverTick()
    {
        var w = new BatteryIslandWindow();
        w.UpdateDevices([new DeviceBatteryInfo("Keychron K8", DeviceCategory.Keyboard, 72, false)], null);
        Pump(500);

        Field<IslandHoverController>(w, "_hoverController").HandleHoverEnter();
        Pump(25);
        Render(w, "island-hover-tick");
        Pump(250);
        Render(w, "island-hover-expanded");
        w.Hide();
    }

    private static void SuppressedOpen()
    {
        var w = new CommandTerminalWindow(_ => true, Sound);
        w.Show();
        Pump(500);

        var translate = Field<TranslateTransform>(w, "WindowTranslate");
        var scale = Field<ScaleTransform>(w, "WindowScale");
        WindowAnimationHelper.IsLowResourceMode = true;
        try
        {
            WindowAnimationHelper.PlaySeamOpen(w, translate, scale);
            Render(w, "suppressed-open");
            Log.Add($"suppressed open opacity={w.Opacity:0.0} scaleY={scale.ScaleY:0.0}");
        }
        finally
        {
            WindowAnimationHelper.IsLowResourceMode = false;
        }
        w.Hide();
    }

    private static void WindowGlitchFrames()
    {
        var w = new HelpWindow(Sound, new FakeUpdateService { Releases = SampleReleases() }, UrlOpener);
        w.Show();
        Pump(500);

        for (int i = 0; i < 3; i++)
        {
            WindowAnimationHelper.TriggerGlitch(w);
            Pump(45);
            Render(w, $"window-glitch-{i + 1}");
        }
        w.Hide();
    }
}
