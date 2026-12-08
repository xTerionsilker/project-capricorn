using System.Windows;
using System.Windows.Controls;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private int _selectedPresetIndex = -1;

    private static List<LaunchPreset> CloneLaunchPresets(IEnumerable<LaunchPreset> presets) =>
        presets.Select(preset => new LaunchPreset
        {
            Name = preset.Name,
            Applications = preset.Applications is null ? [] : [.. preset.Applications]
        }).ToList();

    private void RefreshLaunchPresetsList()
    {
        var items = _launchPresets
            .Select((preset, index) => new PresetListItem(
                index,
                preset.Name,
                string.Join(", ", preset.Applications)))
            .ToList();
        PresetList.ItemsSource = items;
        EmptyPresetsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SaveAndRefreshPresets()
    {
        _onLaunchPresetsChanged?.Invoke(CloneLaunchPresets(_launchPresets));
        RefreshLaunchPresetsList();
    }

    private void NewPresetButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _selectedPresetIndex = -1;
        PresetNameTextBox.Text = string.Empty;
        PresetAppsTextBox.Text = string.Empty;
        PresetStatusText.Visibility = Visibility.Collapsed;
        PresetNameTextBox.Focus();
    }

    private void SavePresetButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        string name = PresetNameTextBox.Text.Trim();
        var applications = PresetAppsTextBox.Text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (name.Length == 0)
        {
            ShowPresetStatus("Укажите название пресета.");
            return;
        }
        if (applications.Count == 0)
        {
            ShowPresetStatus("Добавьте хотя бы одно приложение — по одному на строку.");
            return;
        }
        bool duplicate = _launchPresets
            .Where((_, index) => index != _selectedPresetIndex)
            .Any(preset => string.Equals(preset.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            ShowPresetStatus("Пресет с таким названием уже существует.");
            return;
        }

        PresetStatusText.Visibility = Visibility.Collapsed;
        if (_selectedPresetIndex >= 0 && _selectedPresetIndex < _launchPresets.Count)
        {
            _launchPresets[_selectedPresetIndex].Name = name;
            _launchPresets[_selectedPresetIndex].Applications = applications;
        }
        else
        {
            _launchPresets.Add(new LaunchPreset { Name = name, Applications = applications });
            _selectedPresetIndex = _launchPresets.Count - 1;
        }

        _sound?.Play(SoundEffect.CmdOk);
        SaveAndRefreshPresets();
    }

    private void EditPresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not int index) return;
        if (index < 0 || index >= _launchPresets.Count) return;

        _sound?.Play(SoundEffect.UiClick);
        _selectedPresetIndex = index;
        PresetNameTextBox.Text = _launchPresets[index].Name;
        PresetAppsTextBox.Text = string.Join(Environment.NewLine, _launchPresets[index].Applications);
        PresetStatusText.Visibility = Visibility.Collapsed;
    }

    private void DeletePresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not int index) return;
        if (index < 0 || index >= _launchPresets.Count) return;

        _sound?.Play(SoundEffect.UiClick);
        _launchPresets.RemoveAt(index);
        if (_selectedPresetIndex == index)
        {
            _selectedPresetIndex = -1;
            PresetNameTextBox.Text = string.Empty;
            PresetAppsTextBox.Text = string.Empty;
        }
        else if (_selectedPresetIndex > index)
        {
            _selectedPresetIndex--;
        }
        SaveAndRefreshPresets();
    }

    private void ShowPresetStatus(string message)
    {
        PresetStatusText.Text = message;
        PresetStatusText.Visibility = Visibility.Visible;
        _sound?.Play(SoundEffect.CmdError);
    }

    private sealed record PresetListItem(int Index, string Name, string ApplicationsSummary);
}
