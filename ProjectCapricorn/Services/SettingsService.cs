using System;
using System.IO;
using System.Text.Json;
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
        try
        {
            if (File.Exists(_settingsFile))
            {
                string json = File.ReadAllText(_settingsFile);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                settings.Keybinds ??= [];
                return settings;
            }
        }
        catch
        {
            // Fallback к настройкам по умолчанию при повреждении файла
        }

        return new AppSettings();
    }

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
