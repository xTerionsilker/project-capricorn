using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void OnTaskManagerStateChanged(bool isDisabled)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
        Dispatcher.BeginInvoke(() => UpdateTaskManagerStatus(isDisabled));
    }

    private void UpdateTaskManagerStatus(bool isDisabled)
    {
        TaskMgrStatusText.Text = isDisabled ? "[ЗАБЛОКИРОВАН]" : "[ДОСТУПЕН]";
        TaskMgrStatusText.Foreground = isDisabled ? CapriPalette.HazardRed : CapriPalette.NeonGreen;
        EnableTaskMgrBtn.IsEnabled = isDisabled;
        EnableTaskMgrBtn.Opacity = isDisabled ? 1.0 : 0.45;
    }

    private void EnableTaskMgrButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _prankService?.EnableTaskManager();
        UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
    }

    private void TriggerPrankButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } ||
            !Enum.TryParse<CapriPrankType>(tag, out CapriPrankType prankType))
        {
            return;
        }

        if (!ConfirmPrank(prankType)) return;

        bool started = _onTriggerPrank?.Invoke(prankType) == true;
        if (started)
        {
            _sound?.Play(SoundEffect.GlitchBurst);
            PrankTriggerStatusText.Text = $"[ACTIVE] Пранк запущен: {prankType}";
            PrankTriggerStatusText.Foreground = CapriPalette.NeonGreen;
            UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
        }
        else
        {
            _sound?.Play(SoundEffect.CmdError);
            PrankTriggerStatusText.Text = $"[BUSY] Пранк {prankType} уже активен или недоступен";
            PrankTriggerStatusText.Foreground = CapriPalette.HazardRed;
        }
    }

    private bool ConfirmPrank(CapriPrankType prankType)
    {
        return MessageBox.Show(
            this,
            $"Запустить пранк «{prankType}»? Действие может временно мешать работе системы.",
            "Подтвердить пранк",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private void RestoreAllPranksButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _prankService?.RestoreAll();
        UpdateTaskManagerStatus(_prankService?.IsTaskManagerDisabled() == true);
        PrankTriggerStatusText.Text = "[RESTORED] Все активные пранки сброшены";
        PrankTriggerStatusText.Foreground = CapriPalette.NeonGreen;
    }

    private void PrankOptionsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdatePranksAvailability();
        _onPrankOptionsChanged?.Invoke(new PrankOptions(
            PranksEnabledCheckBox.IsChecked == true,
            PrankMouseInversionCheckBox.IsChecked == true,
            PrankScreenFlipCheckBox.IsChecked == true,
            PrankDisableTaskManagerCheckBox.IsChecked == true,
            PrankWinlockerCheckBox.IsChecked == true,
            PrankKeyboardLockCheckBox.IsChecked == true,
            PrankCrashSpotifyCheckBox.IsChecked == true,
            PrankCrashSteamCheckBox.IsChecked == true,
            PrankDisconnectInternetCheckBox.IsChecked == true,
            PrankMuteSoundCheckBox.IsChecked == true,
            PrankCrashDiscordCheckBox.IsChecked == true,
            PrankCrashBrowserCheckBox.IsChecked == true,
            PrankFakeSystemErrorsCheckBox.IsChecked == true,
            PrankMouseLockCheckBox.IsChecked == true,
            PrankBrowserSearchCheckBox.IsChecked == true,
            PrankKeyboardLayoutCheckBox.IsChecked == true));
    }

    private void ApplyPrankOptionsToUi(PrankOptions options)
    {
        PranksEnabledCheckBox.IsChecked = options.Enabled;
        PrankMouseInversionCheckBox.IsChecked = options.MouseInversionEnabled;
        PrankScreenFlipCheckBox.IsChecked = options.ScreenFlipEnabled;
        PrankDisableTaskManagerCheckBox.IsChecked = options.DisableTaskManagerEnabled;
        PrankWinlockerCheckBox.IsChecked = options.WinlockerEnabled;
        PrankKeyboardLockCheckBox.IsChecked = options.KeyboardLockEnabled;
        PrankCrashSpotifyCheckBox.IsChecked = options.CrashSpotifyEnabled;
        PrankCrashSteamCheckBox.IsChecked = options.CrashSteamEnabled;
        PrankDisconnectInternetCheckBox.IsChecked = options.DisconnectInternetEnabled;
        PrankMuteSoundCheckBox.IsChecked = options.MuteSoundEnabled;
        PrankCrashDiscordCheckBox.IsChecked = options.CrashDiscordEnabled;
        PrankCrashBrowserCheckBox.IsChecked = options.CrashBrowserEnabled;
        PrankFakeSystemErrorsCheckBox.IsChecked = options.FakeSystemErrorsEnabled;
        PrankMouseLockCheckBox.IsChecked = options.MouseLockEnabled;
        PrankBrowserSearchCheckBox.IsChecked = options.BrowserSearchEnabled;
        PrankKeyboardLayoutCheckBox.IsChecked = options.KeyboardLayoutEnabled;
        UpdatePranksAvailability();
    }

    private void UpdatePranksAvailability()
    {
        bool masterEnabled = PranksEnabledCheckBox.IsChecked == true;
        (CheckBox CheckBox, Button TriggerBtn)[] pairs =
        [
            (PrankMouseInversionCheckBox, TriggerMousePrankBtn),
            (PrankScreenFlipCheckBox, TriggerScreenFlipPrankBtn),
            (PrankDisableTaskManagerCheckBox, TriggerTaskMgrPrankBtn),
            (PrankWinlockerCheckBox, TriggerWinlockerPrankBtn),
            (PrankKeyboardLockCheckBox, TriggerKeyboardLockPrankBtn),
            (PrankCrashSpotifyCheckBox, TriggerCrashSpotifyPrankBtn),
            (PrankCrashSteamCheckBox, TriggerCrashSteamPrankBtn),
            (PrankDisconnectInternetCheckBox, TriggerDisconnectInternetPrankBtn),
            (PrankMuteSoundCheckBox, TriggerMuteSoundPrankBtn),
            (PrankCrashDiscordCheckBox, TriggerCrashDiscordPrankBtn),
            (PrankCrashBrowserCheckBox, TriggerCrashBrowserPrankBtn),
            (PrankFakeSystemErrorsCheckBox, TriggerFakeSystemErrorsPrankBtn),
            (PrankMouseLockCheckBox, TriggerMouseLockPrankBtn),
            (PrankBrowserSearchCheckBox, TriggerBrowserSearchPrankBtn),
            (PrankKeyboardLayoutCheckBox, TriggerKeyboardLayoutPrankBtn)
        ];

        foreach (var (checkBox, triggerBtn) in pairs)
        {
            checkBox.IsEnabled = masterEnabled;
            triggerBtn.IsEnabled = masterEnabled && checkBox.IsChecked == true;
        }
    }

    private void BindCaptureButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _isCapturingKeybind = !_isCapturingKeybind;
        BindStatusText.Visibility = Visibility.Collapsed;
        BindCaptureBtn.Content = _isCapturingKeybind
            ? "[НАЖМИТЕ КЛАВИШИ... (ESC ОТМЕНА)]"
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

    private void DeleteBindButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not Guid id) return;
        _sound?.Play(SoundEffect.UiClick);
        _keybinds.RemoveAll(b => b.Id == id);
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
