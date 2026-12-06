using System.Windows.Input;

namespace ProjectCapricorn.Models;

public enum BindableSetting
{
    ResourceLimit = 0,
    SoundEnabled = 1,
    DiscordRpc = 2,
    MusicIsland = 3,
    BatteryIsland = 4,
    SelfReminder = 5,
    IslandsTransparent = 6,
    WindowsTransparent = 7,
    EffectsOnSelectedMonitorOnly = 8,
    AutoCheckUpdates = 9,
    FocusMode = 10,
    PerformanceIsland = 11
}

public sealed class SettingKeybind
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public BindableSetting Setting { get; set; }
    public ModifierKeys Modifiers { get; set; }
    public Key Key { get; set; }
}

public static class KeybindFormatter
{
    public static string GetSettingLabel(BindableSetting setting) => setting switch
    {
        BindableSetting.ResourceLimit => "Жёсткое ограничение ресурсов",
        BindableSetting.SoundEnabled => "Звуки 16-bit",
        BindableSetting.DiscordRpc => "Discord Rich Presence",
        BindableSetting.MusicIsland => "Музыкальный островок",
        BindableSetting.BatteryIsland => "Островок заряда Bluetooth",
        BindableSetting.SelfReminder => "Напоминания Капри",
        BindableSetting.IslandsTransparent => "Полупрозрачность островков",
        BindableSetting.WindowsTransparent => "Полупрозрачность окон",
        BindableSetting.EffectsOnSelectedMonitorOnly => "Эффекты только на выбранном мониторе",
        BindableSetting.AutoCheckUpdates => "Автопроверка обновлений",
        BindableSetting.FocusMode => "Фокус / не беспокоить",
        BindableSetting.PerformanceIsland => "Островок телеметрии",
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Неизвестная настройка для бинда.")
    };

    public static string FormatHotkey(ModifierKeys modifiers, Key key)
    {
        var parts = new List<string>(5);
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(FormatKeyName(key));
        return string.Join(" + ", parts);
    }

    private static string FormatKeyName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => $"Num{key - Key.NumPad0}",
        Key.OemPlus => "+",
        Key.OemMinus => "-",
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        _ => key.ToString()
    };
}
