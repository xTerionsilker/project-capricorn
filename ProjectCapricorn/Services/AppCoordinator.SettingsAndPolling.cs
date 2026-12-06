using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class AppCoordinator
{
    public TimeSpan? GetRemainingSelfReminderTime()
    {
        if (!_settings.SelfReminderEnabled || _nextSelfReminderUtc is not { } targetUtc)
            return null;

        TimeSpan remaining = targetUtc - DateTimeOffset.UtcNow;
        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    public void ScheduleNextSelfReminder()
    {
        _selfReminderTimer.Stop();
        if (!_settings.SelfReminderEnabled || _isShuttingDown || _focusMode.IsEnabled)
        {
            _nextSelfReminderUtc = null;
            return;
        }

        int minMin = Math.Clamp(_settings.SelfReminderMinMinutes, 1, 180);
        int maxMin = Math.Clamp(_settings.SelfReminderMaxMinutes, minMin, 180);
        int delaySeconds = _rand.Next(minMin * 60, (maxMin * 60) + 1);
        _nextSelfReminderUtc = DateTimeOffset.UtcNow.AddSeconds(delaySeconds);
        _selfReminderTimer.Interval = TimeSpan.FromSeconds(delaySeconds);
        _selfReminderTimer.Start();
    }

    private void SelfReminderTimer_Tick(object? sender, EventArgs e)
    {
        _selfReminderTimer.Stop();
        if (_isShuttingDown || !_settings.SelfReminderEnabled || _focusMode.IsEnabled)
        {
            _nextSelfReminderUtc = null;
            return;
        }

        if (_window.IsAnimating || _commandDispatcher.HasPendingSelection || _bubbleService.HasActivePriorityMessage())
        {
            _nextSelfReminderUtc = DateTimeOffset.UtcNow.AddSeconds(10);
            _selfReminderTimer.Interval = TimeSpan.FromSeconds(10);
            _selfReminderTimer.Start();
            return;
        }

        string? monitorDeviceName = GetSelectedMonitor().DeviceName;
        if (_prankService.TryTriggerRandomPrank(monitorDeviceName, out PrankTriggerResult prankResult))
        {
            string prankPhrase = CapriPhrases.GetPrankPhrase(prankResult.Type, _rand);
            _window.ArriveWithLightning(prankPhrase, "[CAPRI//PRANK]", "TRICK", 5);
        }
        else
        {
            string phrase = CapriPhrases.SelfReminderPhrases[_rand.Next(CapriPhrases.SelfReminderPhrases.Length)];
            _window.ArriveWithLightning(phrase, "[CAPRI//REMIND]", "PING", 5);
        }

        ScheduleNextSelfReminder();
    }

    private bool TriggerManualPrank(CapriPrankType prankType)
    {
        if (_isShuttingDown || _focusMode.IsEnabled) return false;
        string? monitorDeviceName = GetSelectedMonitor().DeviceName;
        if (!_prankService.TryStartPrank(prankType, monitorDeviceName, out PrankTriggerResult prankResult))
            return false;

        string prankPhrase = CapriPhrases.GetPrankPhrase(prankResult.Type, _rand);
        _window.ArriveWithLightning(prankPhrase, "[CAPRI//PRANK]", "TRICK", 5);
        return true;
    }

    private void OnPrankOptionsChanged(PrankOptions options)
    {
        _settings.PranksEnabled = options.Enabled;
        _settings.PrankMouseInversionEnabled = options.MouseInversionEnabled;
        _settings.PrankScreenFlipEnabled = options.ScreenFlipEnabled;
        _settings.PrankDisableTaskManagerEnabled = options.DisableTaskManagerEnabled;
        _settings.PrankWinlockerEnabled = options.WinlockerEnabled;
        _settings.PrankKeyboardLockEnabled = options.KeyboardLockEnabled;
        _settings.PrankCrashSpotifyEnabled = options.CrashSpotifyEnabled;
        _settings.PrankCrashSteamEnabled = options.CrashSteamEnabled;
        _settings.PrankDisconnectInternetEnabled = options.DisconnectInternetEnabled;
        _settings.PrankMuteSoundEnabled = options.MuteSoundEnabled;
        _settings.PrankCrashDiscordEnabled = options.CrashDiscordEnabled;
        _settings.PrankCrashBrowserEnabled = options.CrashBrowserEnabled;
        _settings.PrankFakeSystemErrorsEnabled = options.FakeSystemErrorsEnabled;
        _settings.PrankMouseLockEnabled = options.MouseLockEnabled;
        _settings.PrankBrowserSearchEnabled = options.BrowserSearchEnabled;
        _settings.PrankKeyboardLayoutEnabled = options.KeyboardLayoutEnabled;
        _prankService.SetOptions(options);
        SaveSettings();
    }

    private void OnWinlockerRequested(string? monitorDeviceName, string secretPassword)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;
            _windowHost.ShowWinlockerOverlays(
                monitorDeviceName,
                _settings.SelectedMonitorDeviceName,
                _settings.EffectsOnSelectedMonitorOnly,
                secretPassword,
                _soundService,
                _prankService.RestoreWinlocker);
        });
    }

    private void OnWinlockerCloseRequested() =>
        _dispatcher.BeginInvoke(_windowHost.CloseWinlockerOverlays);

    private void ExecutePowerWithAnimation(SystemPowerAction action, Action performPowerOperation)
    {
        _dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown) return;
            _windowHost.ShowPowerTransitionOverlay(GetGlitchTargetBounds(), action, _soundService, performPowerOperation);
        });
    }

    private void OnScaleChanged(double scalePercent)
    {
        _settings.ScalePercent = scalePercent;
        _window.ApplyScale(scalePercent);
        SaveSettings();
        _window.ResetIdleTimer();
    }

    private void OnTimeoutChanged(int timeoutSeconds)
    {
        _settings.IdleTimeoutSeconds = timeoutSeconds;
        SaveSettings();
        _window.ResetIdleTimer();
    }

    private void OnSelfReminderChanged(bool enabled, int minMinutes, int maxMinutes)
    {
        int clampedMin = Math.Clamp(minMinutes, 1, 180);
        int clampedMax = Math.Clamp(maxMinutes, clampedMin, 180);
        _settings.SelfReminderEnabled = enabled;
        _settings.SelfReminderMinMinutes = clampedMin;
        _settings.SelfReminderMaxMinutes = clampedMax;
        SaveSettings();
        ScheduleNextSelfReminder();
    }

    private void OnGlitchLevelChanged(ScreenGlitchLevel glitchLevel)
    {
        _settings.ScreenGlitchLevel = glitchLevel;
        SaveSettings();
        if (!_settings.ResourceLimitEnabled) _screenGlitchService.SetLevel(glitchLevel);
    }

    private void OnSpeechEngineChanged(SpeechRecognitionEngine engine)
    {
        if (_settings.SpeechEngine == engine) return;
        _settings.SpeechEngine = engine;
        SaveSettings();
        if (!_settings.ResourceLimitEnabled) StartSpeechRecognition(engine);
        _ = RefreshMediaStateAsync();
    }

    private void OnMicrophoneChanged(string? deviceName)
    {
        if (string.Equals(_settings.MicrophoneDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.MicrophoneDeviceName = deviceName;
        SaveSettings();
        if (!_settings.ResourceLimitEnabled) StartSpeechRecognition(_settings.SpeechEngine);
    }

    private void OnMicrophoneGainChanged(double gain)
    {
        float clamped = SpeechAudioPipeline.ClampMicrophoneGain(gain);
        if (Math.Abs(_settings.MicrophoneGain - clamped) < 0.001) return;
        _settings.MicrophoneGain = clamped;
        if (_speechService != null) _speechService.MicrophoneGain = clamped;
        SaveSettings();
    }

    private void OnMonitorChanged(string? deviceName)
    {
        if (string.Equals(_settings.SelectedMonitorDeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
        _settings.SelectedMonitorDeviceName = deviceName;
        SaveSettings();
        ScreenBounds? targetBounds = GetGlitchTargetBounds();
        _screenGlitchService.SetTargetMonitorBounds(targetBounds);
        _window.SyncTrailOverlayBounds(targetBounds);
        _windowHost.UpdateMusicIslandPosition(_settings.SelectedMonitorDeviceName);
        _windowHost.UpdateBatteryIslandPosition(_settings.SelectedMonitorDeviceName);
        _windowHost.UpdatePerformanceIslandPosition(_settings.SelectedMonitorDeviceName);
        _window.MoveToMonitorCenter(GetSelectedMonitor());
    }

    private void OnEffectsOnSelectedMonitorOnlyChanged(bool onlySelected)
    {
        _settings.EffectsOnSelectedMonitorOnly = onlySelected;
        SaveSettings();
        ScreenBounds? targetBounds = GetGlitchTargetBounds();
        _screenGlitchService.SetTargetMonitorBounds(targetBounds);
        _window.SyncTrailOverlayBounds(targetBounds);
    }

    public DisplayMonitorInfo GetSelectedMonitor() =>
        DisplayMonitorHelper.ResolveMonitor(_settings.SelectedMonitorDeviceName);

    public ScreenBounds? GetGlitchTargetBounds() =>
        _settings.EffectsOnSelectedMonitorOnly ? ScreenBounds.FromWpfRect(GetSelectedMonitor().BoundsDip) : null;

    private void OnSoundSettingsChanged(bool enabled, double volume)
    {
        _settings.SoundEnabled = enabled;
        _settings.SoundVolume = volume;
        _soundService.IsEnabled = enabled;
        _soundService.Volume = volume;
        SaveSettings();
    }

    private void OnDiscordRpcChanged(bool enabled)
    {
        _settings.DiscordRpcEnabled = enabled;
        SaveSettings();
        _discordRpcService.SetEnabled(enabled);
        UpdateMediaPollingState();
    }

    private void OnMusicIslandChanged(bool enabled)
    {
        _settings.MusicIslandEnabled = enabled;
        SaveSettings();
        if (!enabled) _windowHost.HideMusicIsland();
        UpdateMediaPollingState();
    }

    private void OnMusicProviderChanged(MusicProvider provider)
    {
        _settings.MusicProvider = provider;
        _musicService.Provider = provider;
        SaveSettings();
        if (_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled) _ = RefreshMediaStateAsync();
    }

    private void OnBatteryIslandChanged(bool enabled, int thresholdPercent)
    {
        _settings.BatteryIslandEnabled = enabled;
        _settings.BatteryLowThresholdPercent = thresholdPercent;
        SaveSettings();
        if (!enabled) _windowHost.HideBatteryIsland();
        UpdateBatteryPollingState();
    }

    private void OnIslandsTransparentChanged(bool transparent)
    {
        _settings.IslandsTransparent = transparent;
        SaveSettings();
        _windowHost.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void OnWindowsTransparentChanged(bool transparent)
    {
        _settings.WindowsTransparent = transparent;
        SaveSettings();
        _windowHost.ApplyTransparency(_settings.IslandsTransparent, _settings.WindowsTransparent);
    }

    private void UpdateBatteryPollingState()
    {
        if (_settings.BatteryIslandEnabled && !_focusMode.IsEnabled)
        {
            if (!_batteryPollTimer.IsEnabled) _batteryPollTimer.Start();
            _ = RefreshBatteryStateAsync();
        }
        else
        {
            _batteryPollTimer.Stop();
            if (_focusMode.IsEnabled) _windowHost.HideBatteryIsland();
        }
    }

    private async Task RefreshBatteryStateAsync()
    {
        if (_isBatteryPollInFlight || !_settings.BatteryIslandEnabled || _focusMode.IsEnabled) return;
        _isBatteryPollInFlight = true;
        try
        {
            var devices = await _batteryService.GetConnectedDevicesAsync(_settings.BatteryLowThresholdPercent);
            if (_settings.BatteryIslandEnabled)
                _windowHost.UpdateBatteryIsland(devices, _settings.SelectedMonitorDeviceName);
            else
                _windowHost.HideBatteryIsland();
        }
        finally
        {
            _isBatteryPollInFlight = false;
        }
    }

    private void OnFocusModeChanged(bool enabled)
    {
        if (_settings.FocusModeEnabled != enabled)
        {
            _settings.FocusModeEnabled = enabled;
            SaveSettings();
        }
        _focusMode.SetEnabled(enabled);
    }

    private void OnFocusModeStateChanged(bool enabled)
    {
        _settings.FocusModeEnabled = enabled;
        ApplyFocusMode(enabled);
        _windowHost.SyncSettingsWindowToggles(_settings);
    }

    private void ApplyFocusMode(bool enabled)
    {
        _prankService.SetFocusModeActive(enabled);
        _screenGlitchService.SetFocusModeActive(enabled);
        _window.SetFocusModeIndicator(enabled);
        _window.SetEffectsSuppressed(enabled || _isFullscreenAppActive);

        if (enabled)
        {
            _selfReminderTimer.Stop();
            _nextSelfReminderUtc = null;
            _windowHost.HideMusicIsland();
            _windowHost.HideBatteryIsland();
            _windowHost.HidePerformanceIsland();
        }
        else
        {
            ScheduleNextSelfReminder();
            UpdateMediaPollingState();
            UpdateBatteryPollingState();
            UpdatePerformancePollingState();
        }
        UpdatePollIntervals();
    }

    private void OnPerformanceIslandChanged(bool enabled)
    {
        _settings.PerformanceIslandEnabled = enabled;
        SaveSettings();
        if (!enabled) _windowHost.HidePerformanceIsland();
        UpdatePerformancePollingState();
    }

    private void OnIslandAnchorsChanged(IslandAnchors anchors)
    {
        _settings.MusicIslandAnchor = anchors.Music;
        _settings.BatteryIslandAnchor = anchors.Battery;
        _settings.PerformanceIslandAnchor = anchors.Performance;
        SaveSettings();
        _windowHost.ApplyIslandAnchors(anchors);
    }

    private void OnTtsChanged(bool enabled)
    {
        _settings.TtsEnabled = enabled;
        SaveSettings();
        _speechOutput.IsEnabled = enabled;
        if (!enabled) _speechOutput.Cancel();
    }

    private void OnTtsVoiceChanged(string? voiceId)
    {
        _settings.TtsVoiceId = voiceId;
        SaveSettings();
        _speechOutput.SelectedVoiceId = voiceId;
    }

    private void OnTtsRateChanged(int percent)
    {
        _settings.TtsRatePercent = Math.Clamp(percent, 80, 200);
        SaveSettings();
        _speechOutput.SpeedPercent = _settings.TtsRatePercent;
    }

    private void UpdatePerformancePollingState()
    {
        if (_settings.PerformanceIslandEnabled && !_focusMode.IsEnabled)
        {
            if (!_performancePollTimer.IsEnabled) _performancePollTimer.Start();
            _ = RefreshPerformanceStateAsync();
        }
        else
        {
            _performancePollTimer.Stop();
            if (_focusMode.IsEnabled) _windowHost.HidePerformanceIsland();
        }
    }

    private async Task RefreshPerformanceStateAsync()
    {
        if (_isPerformancePollInFlight || !_settings.PerformanceIslandEnabled || _focusMode.IsEnabled) return;
        _isPerformancePollInFlight = true;
        try
        {
            PerformanceSnapshot snapshot = await Task.Run(_performance.GetSnapshot);
            if (_settings.PerformanceIslandEnabled && !_focusMode.IsEnabled && !_isShuttingDown)
                _windowHost.UpdatePerformanceIsland(snapshot, _settings.SelectedMonitorDeviceName);
        }
        catch
        {
            // Датчики могут быть недоступны — островок просто пропустит обновление.
        }
        finally
        {
            _isPerformancePollInFlight = false;
        }
    }

    private void UpdateMediaPollingState()
    {
        if ((_settings.DiscordRpcEnabled || _settings.MusicIslandEnabled) && !_focusMode.IsEnabled)
        {
            if (!_mediaPollTimer.IsEnabled) _mediaPollTimer.Start();
            _ = RefreshMediaStateAsync();
        }
        else
        {
            _mediaPollTimer.Stop();
            if (_focusMode.IsEnabled) _windowHost.HideMusicIsland();
        }
    }

    private void OnDiscordOptionsChanged(DiscordPresenceOptions options)
    {
        _settings.DiscordShowTrack = options.ShowTrack;
        _settings.DiscordShowTimestamps = options.ShowTimestamps;
        _settings.DiscordShowSpeechEngine = options.ShowSpeechEngine;
        _settings.DiscordShowVersion = options.ShowVersion;
        _settings.DiscordShowDownloadButton = options.ShowDownloadButton;
        _settings.DiscordShowAssets = options.ShowAssets;
        SaveSettings();

        if (_settings.DiscordRpcEnabled) _ = RefreshMediaStateAsync();
    }

    private async Task RefreshMediaStateAsync()
    {
        if (_isMediaPollInFlight || _focusMode.IsEnabled || (!_settings.DiscordRpcEnabled && !_settings.MusicIslandEnabled)) return;
        _isMediaPollInFlight = true;
        try
        {
            MusicTrackInfo? track = await _musicService.GetCurrentTrackAsync();
            if (_settings.DiscordRpcEnabled)
            {
                _discordRpcService.UpdatePresence(
                    track,
                    _settings.SpeechEngine,
                    _appVersion,
                    DiscordPresenceOptions.FromSettings(_settings));
            }

            if (_settings.MusicIslandEnabled)
                _windowHost.UpdateMusicIsland(track, _settings.SelectedMonitorDeviceName);
            else
                _windowHost.HideMusicIsland();
        }
        finally
        {
            _isMediaPollInFlight = false;
        }
    }

    private void OnResourceLimitChanged(bool enabled)
    {
        if (_settings.ResourceLimitEnabled == enabled) return;
        _settings.ResourceLimitEnabled = enabled;
        SaveSettings();
        ApplyResourceLimit(enabled, isInitialStartup: false);
    }

    private void ApplyResourceLimit(bool enabled, bool isInitialStartup)
    {
        _resourceLimiter.Apply(enabled);
        _window.SetLowResourceMode(enabled);
        WindowAnimationHelper.IsLowResourceMode = enabled;
        _screenGlitchService.SetLevel(enabled ? ScreenGlitchLevel.Off : _settings.ScreenGlitchLevel);
        UpdatePollIntervals();

        if (enabled) StopSpeechRecognition();
        else if (!isInitialStartup) StartSpeechRecognition(_settings.SpeechEngine);
    }

    private void CheckFullscreenAppState()
    {
        if (_disposed || _isShuttingDown) return;
        bool active = FullscreenAppDetector.IsFullscreenAppActive();
        if (active == _isFullscreenAppActive) return;

        _isFullscreenAppActive = active;
        WindowAnimationHelper.IsFullscreenSuppressed = active;
        _screenGlitchService.SetSuppressed(active);
        _window.SetEffectsSuppressed(active || _focusMode.IsEnabled);
        UpdatePollIntervals();
    }

    private void UpdatePollIntervals()
    {
        bool limit = _settings.ResourceLimitEnabled;
        _mediaPollTimer.Interval = TimeSpan.FromSeconds(limit ? 5 : (_isFullscreenAppActive ? 3 : 1));
        _batteryPollTimer.Interval = TimeSpan.FromSeconds(limit ? 120 : (_isFullscreenAppActive ? 60 : 30));
        _performancePollTimer.Interval = TimeSpan.FromSeconds(limit ? 10 : 2);
    }

    private void OnKeybindsChanged(List<SettingKeybind> keybinds)
    {
        _settings.Keybinds = keybinds;
        SaveSettings();
        _hotkeyService.SyncHotkeys(_settings.Keybinds);
    }

    private void OnHotkeyPressed(SettingKeybind bind)
    {
        if (_isShuttingDown) return;
        bool newValue = ToggleSettingByBind(bind.Setting);
        _windowHost.SyncSettingsWindowToggles(_settings);
        _soundService.Play(SoundEffect.UiClick);
        string stateText = newValue ? "ВКЛ" : "ВЫКЛ";
        _bubbleService.Show($"{KeybindFormatter.GetSettingLabel(bind.Setting)}: {stateText}", "[SYS//BIND]", stateText, 2);
    }

    private bool ToggleSettingByBind(BindableSetting setting)
    {
        switch (setting)
        {
            case BindableSetting.ResourceLimit:
                OnResourceLimitChanged(!_settings.ResourceLimitEnabled);
                return _settings.ResourceLimitEnabled;
            case BindableSetting.SoundEnabled:
                OnSoundSettingsChanged(!_settings.SoundEnabled, _settings.SoundVolume);
                return _settings.SoundEnabled;
            case BindableSetting.DiscordRpc:
                OnDiscordRpcChanged(!_settings.DiscordRpcEnabled);
                return _settings.DiscordRpcEnabled;
            case BindableSetting.MusicIsland:
                OnMusicIslandChanged(!_settings.MusicIslandEnabled);
                return _settings.MusicIslandEnabled;
            case BindableSetting.BatteryIsland:
                OnBatteryIslandChanged(!_settings.BatteryIslandEnabled, _settings.BatteryLowThresholdPercent);
                return _settings.BatteryIslandEnabled;
            case BindableSetting.SelfReminder:
                OnSelfReminderChanged(!_settings.SelfReminderEnabled, _settings.SelfReminderMinMinutes, _settings.SelfReminderMaxMinutes);
                return _settings.SelfReminderEnabled;
            case BindableSetting.IslandsTransparent:
                OnIslandsTransparentChanged(!_settings.IslandsTransparent);
                return _settings.IslandsTransparent;
            case BindableSetting.WindowsTransparent:
                OnWindowsTransparentChanged(!_settings.WindowsTransparent);
                return _settings.WindowsTransparent;
            case BindableSetting.EffectsOnSelectedMonitorOnly:
                OnEffectsOnSelectedMonitorOnlyChanged(!_settings.EffectsOnSelectedMonitorOnly);
                return _settings.EffectsOnSelectedMonitorOnly;
            case BindableSetting.AutoCheckUpdates:
                OnAutoCheckUpdatesChanged(!_settings.AutoCheckUpdates);
                return _settings.AutoCheckUpdates;
            case BindableSetting.FocusMode:
                OnFocusModeChanged(!_settings.FocusModeEnabled);
                return _settings.FocusModeEnabled;
            case BindableSetting.PerformanceIsland:
                OnPerformanceIslandChanged(!_settings.PerformanceIslandEnabled);
                return _settings.PerformanceIslandEnabled;
            default:
                return false;
        }
    }
}
