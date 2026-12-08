using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface ISettingsService
{
    AppSettings Load();
    void Save(AppSettings settings);
    AppSettings Reset();
}

public class SettingsService : ISettingsService
{
    private static readonly string DefaultSettingsFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ProjectCapricorn");

    private static readonly string DefaultSettingsFile = Path.Combine(DefaultSettingsFolder, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static readonly JsonSerializerOptions LoadOptions = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly string _settingsFile;

    public SettingsService() : this(DefaultSettingsFile)
    {
    }

    public SettingsService(string settingsFilePath)
    {
        _settingsFile = settingsFilePath;
    }

    public AppSettings Load()
    {
        if (!File.Exists(_settingsFile))
        {
            return new AppSettings();
        }

        try
        {
            string json = File.ReadAllText(_settingsFile);
            AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json, LoadOptions);
            if (settings is not null && IsValid(settings))
            {
                return settings;
            }
        }
        catch
        {
            // Несовместимый или повреждённый файл не мигрируем: полный сброс ниже
        }

        var defaults = new AppSettings();
        Save(defaults);
        return defaults;
    }

    private static bool IsValid(AppSettings settings) =>
        Enum.IsDefined(settings.ScreenGlitchLevel) &&
        Enum.IsDefined(settings.SpeechEngine) &&
        Enum.IsDefined(settings.MusicProvider) &&
        Enum.IsDefined(settings.MusicIslandAnchor) &&
        Enum.IsDefined(settings.BatteryIslandAnchor) &&
        Enum.IsDefined(settings.PerformanceIslandAnchor) &&
        settings.Keybinds is not null &&
        settings.Keybinds.All(keybind => Enum.IsDefined(keybind.Setting)) &&
        IsValidLaunchPresets(settings.LaunchPresets);

    private static bool IsValidLaunchPresets(List<LaunchPreset>? presets) =>
        presets is not null &&
        presets.All(preset =>
            preset is not null &&
            !string.IsNullOrWhiteSpace(preset.Name) &&
            preset.Applications is not null &&
            preset.Applications.Count > 0 &&
            preset.Applications.All(app => !string.IsNullOrWhiteSpace(app))) &&
        presets.Select(preset => preset!.Name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count() == presets.Count;

    public void Save(AppSettings settings)
    {
        try
        {
            string? folder = Path.GetDirectoryName(_settingsFile);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsFile, json);
        }
        catch
        {
            // Ошибки сохранения не должны ломать работу приложения
        }
    }

    public AppSettings Reset()
    {
        var defaults = new AppSettings();
        Save(defaults);
        return defaults;
    }
}
