using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private enum PendingPresetAction { None, NewPreset, EditPreset, DeletePreset, CloseWindow, ExitApp }

    private int _selectedPresetIndex = -1;
    private PendingPresetAction _pendingPresetAction = PendingPresetAction.None;
    private int _pendingPresetIndex = -1;
    private bool _allowPresetClose;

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

    private static List<string> ParsePresetApps(string text) =>
        text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private bool IsPresetEditorDirty()
    {
        string name = PresetNameTextBox.Text.Trim();
        var applications = ParsePresetApps(PresetAppsTextBox.Text);
        if (_selectedPresetIndex >= 0 && _selectedPresetIndex < _launchPresets.Count)
        {
            var current = _launchPresets[_selectedPresetIndex];
            return !string.Equals(name, current.Name.Trim(), StringComparison.OrdinalIgnoreCase)
                || !applications.SequenceEqual(current.Applications, StringComparer.OrdinalIgnoreCase);
        }

        return name.Length > 0 || applications.Count > 0;
    }

    private void DiscardPresetEditorChanges()
    {
        if (_selectedPresetIndex >= 0 && _selectedPresetIndex < _launchPresets.Count)
        {
            PresetNameTextBox.Text = _launchPresets[_selectedPresetIndex].Name;
            PresetAppsTextBox.Text = string.Join(Environment.NewLine, _launchPresets[_selectedPresetIndex].Applications);
        }
        else
        {
            PresetNameTextBox.Text = string.Empty;
            PresetAppsTextBox.Text = string.Empty;
        }
    }

    private void ShowPresetConfirm(PendingPresetAction action, int index, string message, string confirmContent)
    {
        _pendingPresetAction = action;
        _pendingPresetIndex = index;
        PresetConfirmText.Text = message;
        ConfirmPresetConfirmBtn.Content = confirmContent;
        PresetConfirmPanel.Visibility = Visibility.Visible;
        ScrollTabContentToTop();
    }

    private void HidePresetConfirm()
    {
        _pendingPresetAction = PendingPresetAction.None;
        _pendingPresetIndex = -1;
        PresetConfirmPanel.Visibility = Visibility.Collapsed;
    }

    private bool TryShowPresetDiscardConfirm(PendingPresetAction action, int index)
    {
        if (!IsPresetEditorDirty()) return false;

        string message = action switch
        {
            PendingPresetAction.NewPreset => "Есть несохранённые правки пресета. Начать новый пресет и сбросить правки?",
            PendingPresetAction.EditPreset => "Есть несохранённые правки пресета. Открыть другой пресет и сбросить правки?",
            PendingPresetAction.CloseWindow => "Есть несохранённые правки пресета. Закрыть окно без сохранения?",
            PendingPresetAction.ExitApp => "Есть несохранённые правки пресета. Выйти из приложения без сохранения?",
            _ => "Есть несохранённые правки пресета. Сбросить их?",
        };
        ShowPresetConfirm(action, index, message, "[СБРОСИТЬ ПРАВКИ]");
        return true;
    }

    private void ScrollTabContentToTop()
    {
        foreach (var scrollViewer in FindVisuals<ScrollViewer>(this))
        {
            if (scrollViewer.ActualHeight > 0)
            {
                scrollViewer.ScrollToHome();
                return;
            }
        }
    }

    private static IEnumerable<T> FindVisuals<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed) yield return typed;
            foreach (var descendant in FindVisuals<T>(child)) yield return descendant;
        }
    }

    private void AttachPresetCloseGuard()
    {
        Closing += PresetWindow_Closing;
    }

    private void PresetWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_allowPresetClose || !IsPresetEditorDirty()) return;

        e.Cancel = true;
        BeginAnimation(UIElement.OpacityProperty, null);
        Opacity = 1.0;
        WindowTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        WindowTranslate.X = 0;
        WindowScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        WindowScale.ScaleY = 1.0;
        ShowPresetConfirm(
            PendingPresetAction.CloseWindow, -1,
            "Есть несохранённые правки пресета. Закрыть окно без сохранения?", "[СБРОСИТЬ ПРАВКИ]");
    }

    private void RequestWindowClose()
    {
        if (TryShowPresetDiscardConfirm(PendingPresetAction.CloseWindow, -1)) return;
        Close();
    }

    private void RequestExitApp()
    {
        _sound?.Play(SoundEffect.UiClick);
        if (TryShowPresetDiscardConfirm(PendingPresetAction.ExitApp, -1)) return;
        DoExitApp();
    }

    private void DoExitApp()
    {
        _allowPresetClose = true;
        _isExiting = true;
        Close();
        if (_onExitApp != null)
        {
            _onExitApp();
        }
        else
        {
            Application.Current.Shutdown();
        }
    }

    private void NewPresetButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (TryShowPresetDiscardConfirm(PendingPresetAction.NewPreset, -1)) return;
        DoNewPreset();
    }

    private void DoNewPreset()
    {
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
        var applications = ParsePresetApps(PresetAppsTextBox.Text);

        if (name.Length == 0)
        {
            ShowPresetStatus("Укажите название пресета.", PresetNameTextBox);
            return;
        }
        if (applications.Count == 0)
        {
            ShowPresetStatus("Добавьте хотя бы одно приложение — по одному на строку.", PresetAppsTextBox);
            return;
        }
        bool duplicate = _launchPresets
            .Where((_, index) => index != _selectedPresetIndex)
            .Any(preset => string.Equals(preset.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
        if (duplicate)
        {
            ShowPresetStatus("Пресет с таким названием уже существует.", PresetNameTextBox);
            return;
        }

        PresetStatusText.Visibility = Visibility.Collapsed;
        HidePresetConfirm();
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
        if (TryShowPresetDiscardConfirm(PendingPresetAction.EditPreset, index)) return;
        DoEditPreset(index);
    }

    private void DoEditPreset(int index)
    {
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
        string presetName = _launchPresets[index].Name;
        string message = IsPresetEditorDirty()
            ? $"Удалить пресет «{presetName}»? Несохранённые правки пресета будут сброшены."
            : $"Удалить пресет «{presetName}»? Действие нельзя отменить.";
        ShowPresetConfirm(PendingPresetAction.DeletePreset, index, message, "[УДАЛИТЬ]");
    }

    private void DoDeletePreset(int index)
    {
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

    private void CancelPresetConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        HidePresetConfirm();
    }

    private void ConfirmPresetConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        var action = _pendingPresetAction;
        int index = _pendingPresetIndex;
        HidePresetConfirm();

        switch (action)
        {
            case PendingPresetAction.NewPreset:
                DoNewPreset();
                break;
            case PendingPresetAction.EditPreset:
                DoEditPreset(index);
                break;
            case PendingPresetAction.DeletePreset:
                if (IsPresetEditorDirty()) DiscardPresetEditorChanges();
                DoDeletePreset(index);
                break;
            case PendingPresetAction.CloseWindow:
                _allowPresetClose = true;
                Close();
                break;
            case PendingPresetAction.ExitApp:
                DoExitApp();
                break;
        }
    }

    private void ShowPresetStatus(string message, UIElement? focusTarget = null)
    {
        PresetStatusText.Text = message;
        PresetStatusText.Visibility = Visibility.Visible;
        _sound?.Play(SoundEffect.CmdError);
        focusTarget?.Focus();
    }

    private sealed record PresetListItem(int Index, string Name, string ApplicationsSummary);
}
