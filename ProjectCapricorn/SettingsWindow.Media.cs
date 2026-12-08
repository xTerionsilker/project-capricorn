using System;
using System.Windows;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class SettingsWindow
{
    private void DiscordRpcCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdateDiscordElementsAvailability();
        _onDiscordRpcChanged(DiscordRpcCheckBox.IsChecked == true);
    }

    private void DiscordOptionCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        _sound?.Play(SoundEffect.UiClick);
        UpdateDiscordElementsAvailability();
        _onDiscordOptionsChanged?.Invoke(ReadDiscordOptions());
    }

    private void UpdateDiscordElementsAvailability()
    {
        bool rpcEnabled = DiscordRpcCheckBox.IsChecked == true;
        DiscordElementsPanel.IsEnabled = rpcEnabled;
        DiscordElementsHeaderText.Foreground = rpcEnabled ? CapriPalette.NeonGreen : CapriPalette.MutedBlue;
        DiscordShowTimestampsCheckBox.IsEnabled = DiscordShowTrackCheckBox.IsChecked == true;
    }

    private DiscordPresenceOptions ReadDiscordOptions() => new(
        DiscordShowTrackCheckBox.IsChecked == true,
        DiscordShowTimestampsCheckBox.IsChecked == true,
        DiscordShowSpeechEngineCheckBox.IsChecked == true,
        DiscordShowVersionCheckBox.IsChecked == true,
        DiscordShowDownloadButtonCheckBox.IsChecked == true,
        DiscordShowAssetsCheckBox.IsChecked == true);

    private void MusicProviderComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int idx = MusicProviderComboBox.SelectedIndex;
        if (idx < 0 || idx >= AllowedMusicProviders.Length) return;
        _sound?.Play(SoundEffect.UiClick);
        _onMusicProviderChanged?.Invoke(AllowedMusicProviders[idx]);
    }
}
