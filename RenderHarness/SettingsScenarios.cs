using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace RenderHarness;

internal static partial class Program
{
    private static SettingsWindowRequest BuildRequest(
        bool edge,
        IReadOnlyList<SettingKeybind>? keybinds = null,
        IReadOnlyList<LaunchPreset>? presets = null,
        IReadOnlyList<UsbDriveInfo>? usbDrives = null,
        IReadOnlyCollection<Guid>? failedIds = null,
        Func<bool, bool>? onAutoStartChanged = null)
    {
        var s = new AppSettings();
        if (edge)
        {
            s.FocusModeEnabled = true;
            s.SoundEnabled = false;
            s.SelfReminderEnabled = false;
            s.DiscordRpcEnabled = false;
        }
        var options = edge
            ? new DiscordPresenceOptions(false, false, false, false, false, false)
            : DiscordPresenceOptions.FromSettings(s);
        keybinds ??= s.Keybinds;
        presets ??= s.LaunchPresets;
        usbDrives ??= [];
        failedIds ??= [];
        var (plannerReminders, plannerCalendar) = CreateSamplePlannerServices();

        return new SettingsWindowRequest(
            ScalePercent: s.ScalePercent,
            IdleTimeoutSeconds: s.IdleTimeoutSeconds,
            GlitchLevel: s.ScreenGlitchLevel,
            SpeechEngine: s.SpeechEngine,
            SoundEnabled: s.SoundEnabled,
            SoundVolume: s.SoundVolume,
            DiscordRpcEnabled: s.DiscordRpcEnabled,
            OnScaleChanged: _ => { },
            OnTimeoutChanged: _ => { },
            OnGlitchLevelChanged: _ => { },
            OnSpeechEngineChanged: _ => { },
            OnSoundSettingsChanged: (_, _) => { },
            OnDiscordRpcChanged: _ => { },
            SoundService: Sound,
            AutoCheckUpdates: s.AutoCheckUpdates,
            OnAutoCheckUpdatesChanged: _ => { },
            AutoDownloadUpdates: s.AutoDownloadUpdates,
            OnAutoDownloadUpdatesChanged: _ => { },
            OnCheckUpdatesManual: () => Task.FromResult("simulated"),
            MicrophoneDeviceName: s.MicrophoneDeviceName,
            OnMicrophoneChanged: _ => { },
            MicrophoneGain: s.MicrophoneGain,
            OnMicrophoneGainChanged: _ => { },
            SelectedMonitorDeviceName: s.SelectedMonitorDeviceName,
            OnMonitorChanged: _ => { },
            EffectsOnSelectedMonitorOnly: s.EffectsOnSelectedMonitorOnly,
            OnEffectsOnSelectedMonitorOnlyChanged: _ => { },
            GetAutoStartEnabled: () => false,
            OnAutoStartChanged: onAutoStartChanged ?? (_ => true),
            OnOpenCommandTerminal: () => { },
            OnShutdownApp: () => { },
            DiscordOptions: options,
            OnDiscordOptionsChanged: _ => { },
            MusicIslandEnabled: s.MusicIslandEnabled,
            OnMusicIslandChanged: _ => { },
            BatteryIslandEnabled: s.BatteryIslandEnabled,
            BatteryLowThresholdPercent: s.BatteryLowThresholdPercent,
            OnBatteryIslandChanged: (_, _) => { },
            MusicProvider: s.MusicProvider,
            OnMusicProviderChanged: _ => { },
            SelfReminderEnabled: s.SelfReminderEnabled,
            SelfReminderMinMinutes: s.SelfReminderMinMinutes,
            SelfReminderMaxMinutes: s.SelfReminderMaxMinutes,
            OnSelfReminderChanged: (_, _, _) => { },
            ResourceLimitEnabled: s.ResourceLimitEnabled,
            OnResourceLimitChanged: _ => { },
            Keybinds: keybinds,
            OnKeybindsChanged: _ => { },
            GetFailedBindIds: () => failedIds,
            GetRemainingSelfReminderTime: () => TimeSpan.FromMinutes(12),
            OnPerformFullUninstall: () => { },
            UsbTriggerVolumeSerial: s.UsbTriggerVolumeSerial,
            UsbTriggerDriveLabel: s.UsbTriggerDriveLabel,
            GetRemovableDrives: () => usbDrives,
            OnUsbTriggerSaved: _ => true,
            FocusModeEnabled: s.FocusModeEnabled,
            OnFocusModeChanged: _ => { },
            PerformanceIslandEnabled: s.PerformanceIslandEnabled,
            OnPerformanceIslandChanged: _ => { },
            IslandAnchors: IslandAnchors.FromSettings(s),
            OnIslandAnchorsChanged: _ => { },
            OnResetAllSettings: () => new AppSettings(),
            UpdateService: new FakeUpdateService(),
            UrlOpener: UrlOpener,
            LaunchPresets: presets,
            OnLaunchPresetsChanged: _ => { },
            DefenderExclusion: new FakeDefenderExclusion(),
            Reminders: plannerReminders,
            Calendar: plannerCalendar);
    }

    private static (ReminderService Reminders, CalendarService Calendar) CreateSamplePlannerServices()
    {
        string directory = Path.Combine(Path.GetTempPath(), "capricorn-render-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var reminders = new ReminderService(Path.Combine(directory, "reminders.json"));
        var calendar = new CalendarService(Path.Combine(directory, "calendar.json"));
        DateTime now = DateTime.Now;

        reminders.Add("Позвонить маме", now.AddMinutes(25));
        reminders.Add("Купить молоко, хлеб и очень длинное название задачи, которое не влезает в одну строку", now.Date.AddDays(1).AddHours(9));
        reminders.Add("Просроченное дело: забрать посылку", now.AddMinutes(-40));

        calendar.Add("Совещание с командой", "Подключиться за 5 минут, захватить отчёт за месяц.",
            now.Date.AddHours(16), now.Date.AddHours(17), CalendarRecurrence.Weekly, 15);
        calendar.Add("Пробежка в парке", null, now.Date.AddDays(-2).AddHours(8), null, CalendarRecurrence.Daily, 5);
        calendar.Add("День рождения мамы", "Заказать цветы заранее и позвонить до обеда.",
            now.Date.AddDays(1).AddHours(12), null, CalendarRecurrence.None, 60);
        calendar.Add("Очень длинное название регулярного события календаря для проверки переноса строк", null,
            now.Date.AddDays(2).AddHours(10), null, CalendarRecurrence.Monthly, 1440);

        return (reminders, calendar);
    }

    private static void SelectTab(Window w, int index)
        => Find<TabControl>(w, "SettingsTabControl").SelectedIndex = index;

    private static void SettingsDefaultTab(int tab, string pngName, bool scrollToBottom = false)
    {
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false));
        w.Show();
        Pump(450);
        SelectTab(w, tab);
        Pump(200);
        if (scrollToBottom)
        {
            ScrollVisibleToEnd(w);
            Pump(150);
        }
        Render(w, pngName);
        w.Hide();
    }

    private static void SettingsEdgeTab(int tab, string pngName, bool edge = true, Action<ProjectCapricorn.SettingsWindow>? inject = null)
    {
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: edge));
        w.Show();
        Pump(450);
        SelectTab(w, tab);
        Pump(200);
        inject?.Invoke(w);
        Pump(150);
        Render(w, pngName);
        w.Hide();
    }

    private static void EdgeTab1()
        => SettingsEdgeTab(0, "settings-edge-tab1");

    private static void EdgeTab2()
        => SettingsEdgeTab(1, "settings-edge-tab2", edge: false, w =>
        {
            var combo = Find<ComboBox>(w, "MonitorComboBox");
            combo.ItemsSource = new[]
            {
                "1 · DISPLAY1 — UltraWide Neo G9 5120×1440 @ 240 Гц (основной)",
                "2 · DISPLAY2 — Очень длинное название монитора с дополнительными уточнениями модели 3840×2160"
            };
            combo.SelectedIndex = 1;
        });

    private static void EdgeTab3()
    {
        var req = BuildRequest(edge: false) with { MicrophoneGain = 3.0 };
        var w = new ProjectCapricorn.SettingsWindow(req);
        w.Show(); Pump(450); SelectTab(w, 2); Pump(200);
        var combo = Find<ComboBox>(w, "MicrophoneComboBox");
        combo.ItemsSource = new[]
        {
            "По умолчанию",
            "USB Microphone (Very Long Device Name Edition) with Extra Suffixes 1234567890"
        };
        combo.SelectedIndex = 1;
        Pump(150);
        Render(w, "settings-edge-tab3");
        w.Hide();
    }

    private static void EdgeTab4()
        => SettingsEdgeTab(3, "settings-edge-tab4");

    private static void EdgeTab5()
    {
        var drives = new List<UsbDriveInfo>
        {
            new("E:", "MY-VERY-LONG-VOLUME-LABEL-FOR-USB-TRIGGER-TESTING", "A1B2-C3D4", 64L * 1024 * 1024 * 1024),
            new("F:", "Флешка с длинным русским названием и пробелами внутри", "FFFF-0000", 8L * 1024 * 1024 * 1024),
        };
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false, usbDrives: drives));
        w.Show(); Pump(450); SelectTab(w, 4); Pump(200);
        ScrollVisibleToEnd(w); Pump(150);
        Render(w, "settings-edge-tab5");
        w.Hide();
    }

    private static ProjectCapricorn.SettingsWindow CreateEdgeKeybindsWindow()
    {
        var binds = Enum.GetValues<BindableSetting>().Select((setting, i) => new SettingKeybind
        {
            Setting = setting,
            Modifiers = ModifierKeys.Control | ModifierKeys.Alt |
                        (i % 3 == 0 ? ModifierKeys.Shift : 0) |
                        (i % 4 == 0 ? ModifierKeys.Windows : 0),
            Key = Key.A + i,
        }).ToList();
        var failed = new List<Guid> { binds[0].Id, binds[10].Id };
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false, keybinds: binds, failedIds: failed));
        w.Show(); Pump(450); SelectTab(w, 5); Pump(250);
        return w;
    }

    private static void EdgeTab6()
    {
        var w = CreateEdgeKeybindsWindow();
        Render(w, "settings-edge-tab6");
        w.Hide();
    }

    private static void EdgeTab6Bottom()
    {
        var w = CreateEdgeKeybindsWindow();
        ScrollVisibleToEnd(w); Pump(150);
        Render(w, "settings-edge-tab6-bottom");
        w.Hide();
    }

    private static void EdgeTab7()
    {
        var presets = new List<LaunchPreset>
        {
            new() { Name = "Хикка", Applications = ["спотифай", "дискорд", "стим", "телеграм"] },
            new() { Name = "Очень длинное название пресета которое не должно ломать верстку списка", Applications = ["вс код", "спотифай", "браузер"] },
            new() { Name = "Без приложений", Applications = [] },
        };
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false, presets: presets));
        w.Show(); Pump(450); SelectTab(w, 6); Pump(250);
        try
        {
            Find<TextBox>(w, "PresetNameTextBox").Text = new string('Д', 90);
            Find<TextBox>(w, "PresetAppsTextBox").Text =
                "очень длинное поисковое название приложения которое не помещается в одну строку\n" +
                string.Join("\n", Enumerable.Repeat("ещё одна длинная строка поиска приложения номер три", 4));
            Pump(150);
        }
        catch (Exception ex) { Log.Add($"  preset editor inject: {ex.Message}"); }
        Render(w, "settings-edge-tab7");
        w.Hide();
    }

    private static void VerifyAutoStartFail()
    {
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false, onAutoStartChanged: _ => false));
        w.Show(); Pump(450); SelectTab(w, 4); Pump(200);
        Find<CheckBox>(w, "AutoStartCheckBox").IsChecked = true;
        Pump(300);
        Render(w, "verify-autostart-fail");
        var status = Find<TextBlock>(w, "AutoStartStatusText");
        Log.Add($"autostart status visible={status.Visibility} checked={Find<CheckBox>(w, "AutoStartCheckBox").IsChecked}");
        w.Hide();
    }

    private static void VerifyPresetFlow()
    {
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false));
        w.Show(); Pump(450); SelectTab(w, 6); Pump(200);
        Find<TextBox>(w, "PresetNameTextBox").Text = "Грязные правки";
        InvokePrivate(w, "EditPresetButton_Click", new Button { Tag = 0 }, null);
        Pump(300);
        Render(w, "verify-preset-dirty-confirm");
        Log.Add($"confirm panel visible={Find<FrameworkElement>(w, "PresetConfirmPanel").Visibility}");
        InvokePrivate(w, "ConfirmPresetConfirmButton_Click", null, null);
        Pump(200);
        Log.Add($"preset after discard-confirm name='{Find<TextBox>(w, "PresetNameTextBox").Text}'");

        Find<TextBox>(w, "PresetNameTextBox").Text = "Ещё правки";
        w.Close();
        Pump(800);
        Log.Add($"after dirty close attempt visible={w.IsVisible} opacity={w.Opacity}");
        Render(w, "verify-preset-close-guard");
        InvokePrivate(w, "ConfirmPresetConfirmButton_Click", null, null);
        Pump(600);
        Log.Add($"after confirm close visible={w.IsVisible}");
    }

    private static void VerifyBindDelete()
    {
        var w = new ProjectCapricorn.SettingsWindow(BuildRequest(edge: false));
        w.Show(); Pump(450); SelectTab(w, 5); Pump(200);
        var list = Find<ItemsControl>(w, "KeybindsList");
        int before = list.ItemsSource.Cast<object>().Count();
        var first = list.ItemsSource.Cast<object>().First();
        var id = first.GetType().GetProperty("Id")!.GetValue(first);
        InvokePrivate(w, "DeleteBindButton_Click", new Button { Tag = id }, null);
        Pump(300);
        Render(w, "verify-bind-delete-confirm");
        InvokePrivate(w, "ConfirmBindDeleteButton_Click", null, null);
        Pump(200);
        int after = Find<ItemsControl>(w, "KeybindsList").ItemsSource.Cast<object>().Count();
        Log.Add($"binds before={before} after={after}");
        w.Hide();
    }
}
