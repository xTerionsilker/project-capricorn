using System;
using System.Threading.Tasks;
using System.Windows;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void AutoUpdateCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onAutoCheckUpdatesChanged?.Invoke(AutoUpdateCheckBox.IsChecked == true);
        UpdateAutoDownloadAvailability();
    }

    private void AutoDownloadUpdatesCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onAutoDownloadUpdatesChanged?.Invoke(AutoDownloadUpdatesCheckBox.IsChecked == true);
    }

    private void UpdateAutoDownloadAvailability()
    {
        bool autoCheckEnabled = AutoUpdateCheckBox.IsChecked == true;
        AutoDownloadUpdatesCheckBox.IsEnabled = autoCheckEnabled;
        AutoDownloadHint.Text = autoCheckEnabled
            ? "Скачает и перезапустится без окна-предложения"
            : "Доступно при включённом автообновлении";
    }

    private int _autoStartQueryVersion;
    private int _usbQueryVersion;

    private async Task LoadAutoStartAsync(Func<bool> query)
    {
        int version = ++_autoStartQueryVersion;
        AutoStartCheckBox.IsEnabled = false;
        try
        {
            bool enabled = await Task.Run(query);
            if (version == _autoStartQueryVersion) AutoStartCheckBox.IsChecked = enabled;
        }
        catch (Exception)
        {
            if (version != _autoStartQueryVersion) return;
            AutoStartStatusText.Text = "Не удалось проверить автозапуск.";
            AutoStartStatusText.Visibility = Visibility.Visible;
        }
        finally
        {
            if (version == _autoStartQueryVersion) AutoStartCheckBox.IsEnabled = true;
        }
    }

    private void AutoStartCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized || !AutoStartCheckBox.IsEnabled) return;
        _sound?.Play(SoundEffect.UiClick);
        bool desired = AutoStartCheckBox.IsChecked == true;
        bool applied = _onAutoStartChanged?.Invoke(desired) ?? true;
        if (!applied)
        {
            _isInitialized = false;
            AutoStartCheckBox.IsChecked = !desired;
            _isInitialized = true;
            AutoStartStatusText.Text = "Не удалось настроить автозапуск. Проверьте Планировщик заданий и повторите попытку.";
            AutoStartStatusText.Visibility = Visibility.Visible;
        }
        else
        {
            AutoStartStatusText.Visibility = Visibility.Collapsed;
        }
    }

    private void RefreshUsbDrivesButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _ = RefreshUsbDrivesListAsync();
    }

    private void SaveUsbTriggerButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        int idx = UsbDriveComboBox.SelectedIndex;
        UsbDriveInfo? selectedDrive = idx >= 0 && idx < _usbDrives.Count ? _usbDrives[idx] : null;
        if (_onUsbTriggerSaved != null && !_onUsbTriggerSaved(selectedDrive))
        {
            UsbTriggerStatusText.Text = "[ОШИБКА СОХРАНЕНИЯ]";
            UsbTriggerStatusText.Foreground = CapriPalette.HazardRed;
            return;
        }

        _savedUsbSerial = selectedDrive?.VolumeSerial;
        _savedUsbLabel = selectedDrive?.DisplayLabel;
        UpdateUsbTriggerStatus();
    }

    private async Task RefreshUsbDrivesListAsync()
    {
        int version = ++_usbQueryVersion;
        SaveUsbTriggerBtn.IsEnabled = UsbDriveComboBox.IsEnabled = RefreshUsbDrivesBtn.IsEnabled = false;
        System.Collections.Generic.IReadOnlyList<UsbDriveInfo> drives;
        try
        {
            drives = await Task.Run(() => _getRemovableDrives?.Invoke() ?? UsbTriggerService.EnumerateRemovableDrives());
        }
        catch (Exception)
        {
            if (version != _usbQueryVersion) return;
            RefreshUsbDrivesBtn.IsEnabled = true;
            UsbTriggerStatusText.Text = "[ОШИБКА ЧТЕНИЯ USB]";
            UsbTriggerStatusText.Foreground = CapriPalette.HazardRed;
            return;
        }
        if (version != _usbQueryVersion) return;
        SaveUsbTriggerBtn.IsEnabled = UsbDriveComboBox.IsEnabled = RefreshUsbDrivesBtn.IsEnabled = true;
        UpdateUsbTriggerStatus();
        _usbDrives.Clear();
        var labels = new System.Collections.Generic.List<string>();

        _usbDrives.Add(null);
        labels.Add("[НЕ ВЫБРАНО — ОТКЛЮЧИТЬ]");

        int selectedIndex = 0;

        foreach (UsbDriveInfo drive in drives)
        {
            _usbDrives.Add(drive);
            labels.Add(drive.DisplayLabel);
            if (!string.IsNullOrWhiteSpace(_savedUsbSerial) &&
                string.Equals(drive.VolumeSerial, _savedUsbSerial, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = _usbDrives.Count - 1;
            }
        }

        UsbDriveComboBox.ItemsSource = labels;
        UsbDriveComboBox.SelectedIndex = selectedIndex;
    }

    private void UpdateUsbTriggerStatus()
    {
        if (string.IsNullOrWhiteSpace(_savedUsbSerial))
        {
            UsbTriggerStatusText.Text = "[НЕ НАСТРОЕНО]";
            UsbTriggerStatusText.Foreground = CapriPalette.MutedBlue;
            return;
        }

        string display = string.IsNullOrWhiteSpace(_savedUsbLabel) ? $"[{_savedUsbSerial}]" : _savedUsbLabel;
        UsbTriggerStatusText.Text = $"[АКТИВНО: {display}]";
        UsbTriggerStatusText.Foreground = CapriPalette.NeonGreen;
    }

    private const string ProjectBoardUrl = "https://github.com/users/xTerionsilker/projects/3/views/1";
    private const string WebsiteUrl = "https://xterionsilker.github.io/ProjectCapricorn.github.io/";

    private void OpenTerminalButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _onOpenCommandTerminal?.Invoke();
    }

    private void OpenProjectBoardButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        OpenExternalUrl(ProjectBoardUrl, "GitHub Projects");
    }

    private void OpenWebsiteButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        OpenExternalUrl(WebsiteUrl, "сайт");
    }

    private void ResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        ResetSettingsBtn.Visibility = Visibility.Collapsed;
        ResetSettingsConfirmPanel.Visibility = Visibility.Visible;
    }

    private void CancelResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        ResetSettingsConfirmPanel.Visibility = Visibility.Collapsed;
        ResetSettingsBtn.Visibility = Visibility.Visible;
    }

    private void ConfirmResetSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        AppSettings resetSettings = _onResetAllSettings?.Invoke() ?? new AppSettings();
        ApplyAllSettingsToUi(resetSettings);
        ResetSettingsConfirmPanel.Visibility = Visibility.Collapsed;
        ResetSettingsBtn.Visibility = Visibility.Visible;
    }

    private void UninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        UninstallBtn.Visibility = Visibility.Collapsed;
        UninstallConfirmPanel.Visibility = Visibility.Visible;
    }

    private void CancelUninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        UninstallConfirmPanel.Visibility = Visibility.Collapsed;
        UninstallBtn.Visibility = Visibility.Visible;
    }

    private void ConfirmUninstallButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.ShutdownPowerOff);
        _isExiting = true;
        _onFullUninstallRequested?.Invoke();
    }

    private void OpenExternalUrl(string url, string targetName)
    {
        try
        {
            _urlOpener.Open(url);
        }
        catch (Exception ex)
        {
            UpdateStatusText.Visibility = Visibility.Visible;
            UpdateStatusText.Foreground = CapriPalette.HazardRed;
            UpdateStatusText.Text = $"Не удалось открыть {targetName}: {ex.Message}";
        }
    }

    private async void CheckUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_onCheckUpdatesNow == null) return;
        _sound?.Play(SoundEffect.UiClick);
        CheckUpdatesBtn.IsEnabled = false;
        UpdateStatusText.Visibility = Visibility.Visible;
        UpdateStatusText.Foreground = CapriPalette.ElectricBlue;
        UpdateStatusText.Text = "Проверка релизов GitHub…";
        try
        {
            UpdateStatusText.Text = await _onCheckUpdatesNow();
        }
        finally
        {
            CheckUpdatesBtn.IsEnabled = true;
        }
    }

    private async void AddDefenderExclusionButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        AddDefenderExclusionBtn.IsEnabled = false;
        DefenderStatusText.Visibility = Visibility.Visible;
        DefenderStatusText.Foreground = CapriPalette.ElectricBlue;
        DefenderStatusText.Text = "Запрашиваю повышение прав [ADMIN] и добавляю исключение Defender…";

        string folder = _defenderExclusion.AppFolderPath;
        bool ok;
        string? errorMessage;
        try
        {
            (ok, errorMessage) = await Task.Run(() =>
            {
                bool success = _defenderExclusion.TryAddExclusion(folder, out string? error);
                return (success, error);
            });
        }
        catch (Exception ex)
        {
            ok = false;
            errorMessage = ex.Message;
        }
        finally
        {
            AddDefenderExclusionBtn.IsEnabled = true;
        }

        if (ok)
        {
            DefenderStatusText.Foreground = CapriPalette.NeonGreen;
            DefenderStatusText.Text = $"Исключение добавлено: {folder}";
        }
        else
        {
            DefenderStatusText.Foreground = CapriPalette.HazardRed;
            DefenderStatusText.Text = $"Не удалось добавить исключение Defender: {errorMessage ?? "неизвестная ошибка"}";
        }
    }

    private void ResourceLimitCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        _onResourceLimitChanged?.Invoke(ResourceLimitCheckBox.IsChecked == true);
    }
}
