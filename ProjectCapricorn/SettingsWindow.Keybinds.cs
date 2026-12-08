using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void BindCaptureButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _isCapturingKeybind = !_isCapturingKeybind;
        BindStatusText.Visibility = Visibility.Collapsed;
        BindCaptureBtn.Content = _isCapturingKeybind
            ? "[НАЖМИТЕ КЛАВИШИ… (ESC ОТМЕНА)]"
            : (_capturedKey != Key.None ? $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]" : "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]");
    }

    private void HandleKeybindCapture(KeyEventArgs e)
    {
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            _isCapturingKeybind = false;
            BindCaptureBtn.Content = _capturedKey != Key.None ? $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]" : "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]";
            return;
        }
        if (GlobalHotkeyService.IsModifierOnlyKey(key)) return;

        _capturedModifiers = Keyboard.Modifiers;
        _capturedKey = key;
        _isCapturingKeybind = false;
        BindCaptureBtn.Content = $"[{KeybindFormatter.FormatHotkey(_capturedModifiers, _capturedKey)}]";
        _sound?.Play(SoundEffect.UiTick);
    }

    private void AddBindButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_capturedKey == Key.None)
        {
            BindStatusText.Text = "Сначала захватите клавишу или комбинацию клавиш.";
            BindStatusText.Visibility = Visibility.Visible;
            return;
        }

        int idx = BindSettingComboBox.SelectedIndex;
        BindableSetting setting = idx >= 0 && idx < AllBindableSettings.Length ? AllBindableSettings[idx] : BindableSetting.ResourceLimit;
        _keybinds.RemoveAll(b => b.Modifiers == _capturedModifiers && b.Key == _capturedKey);
        _keybinds.Add(new SettingKeybind { Setting = setting, Modifiers = _capturedModifiers, Key = _capturedKey });

        _capturedModifiers = ModifierKeys.None;
        _capturedKey = Key.None;
        BindCaptureBtn.Content = "[НАЖМИТЕ ДЛЯ ЗАХВАТА КЛАВИШ]";
        BindStatusText.Visibility = Visibility.Collapsed;
        SaveAndRefreshKeybinds();
    }

    private Guid _pendingBindDeleteId = Guid.Empty;

    private void DeleteBindButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not Guid id) return;
        _sound?.Play(SoundEffect.UiClick);
        var bind = _keybinds.FirstOrDefault(b => b.Id == id);
        _pendingBindDeleteId = id;
        BindConfirmText.Text = bind != null
            ? $"Удалить бинд «{KeybindFormatter.GetSettingLabel(bind.Setting)}» ({KeybindFormatter.FormatHotkey(bind.Modifiers, bind.Key)})? Действие нельзя отменить."
            : "Удалить этот бинд? Действие нельзя отменить.";
        BindConfirmPanel.Visibility = Visibility.Visible;
        ScrollTabContentToTop();
    }

    private void CancelBindDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _pendingBindDeleteId = Guid.Empty;
        BindConfirmPanel.Visibility = Visibility.Collapsed;
    }

    private void ConfirmBindDeleteButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _keybinds.RemoveAll(b => b.Id == _pendingBindDeleteId);
        _pendingBindDeleteId = Guid.Empty;
        BindConfirmPanel.Visibility = Visibility.Collapsed;
        SaveAndRefreshKeybinds();
    }

    private void SaveAndRefreshKeybinds()
    {
        _onKeybindsChanged?.Invoke(_keybinds.Select(b => new SettingKeybind { Id = b.Id, Setting = b.Setting, Modifiers = b.Modifiers, Key = b.Key }).ToList());
        RefreshKeybindsList();
    }

    private void RefreshKeybindsList()
    {
        var failed = _getFailedBindIds?.Invoke();
        var items = _keybinds.Select(b =>
        {
            bool isFailed = failed != null && failed.Contains(b.Id);
            return new KeybindListItem(b.Id, KeybindFormatter.GetSettingLabel(b.Setting), KeybindFormatter.FormatHotkey(b.Modifiers, b.Key),
                isFailed ? "Конфликт: комбинация уже занята в системе" : "", isFailed ? Visibility.Visible : Visibility.Collapsed);
        }).ToList();
        KeybindsList.ItemsSource = items;
        EmptyBindsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private sealed record KeybindListItem(Guid Id, string SettingLabel, string HotkeyText, string StatusNote, Visibility StatusVisibility);
}
