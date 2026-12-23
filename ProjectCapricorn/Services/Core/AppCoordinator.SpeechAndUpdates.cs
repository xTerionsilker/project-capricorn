using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed partial class AppCoordinator
{
    public void ResetWakeWord()
    {
        _wakeWordDetector.Reset();
        _isWakeSessionActive = false;
        _transcriptHideTimer.Stop();
        SyncTranscriptWindowState();
    }

    private void OnSpeechRecognized(string rawText)
    {
        if (!_wakeWordDetector.ProcessInput(rawText, out string? commandText, out bool isWakeTriggered))
        {
            if (_commandDispatcher.HasPendingSelection || _commandDispatcher.HasPendingConfirmation)
            {
                string trimmedRaw = rawText.Trim();
                if (!string.IsNullOrEmpty(trimmedRaw) && _dispatcher.IsAvailable)
                {
                    _ = _dispatcher.BeginInvoke(() =>
                    {
                        if (!_dispatcher.IsAvailable) return;
                        ShowWakeTranscript(trimmedRaw);
                        if (_commandDispatcher.TryHandlePendingConfirmationInput(trimmedRaw)
                            || _commandDispatcher.TryHandlePendingSelectionInput(trimmedRaw))
                        {
                            _window.ResetIdleTimer();
                            ScheduleNextSelfReminder();
                        }
                    });
                }
            }
            return;
        }

        if (!_dispatcher.IsAvailable) return;

        _ = _dispatcher.BeginInvoke(() =>
        {
            if (!_dispatcher.IsAvailable) return;
            _window.ResetIdleTimer();
            ScheduleNextSelfReminder();
            if (_window.IsDeparted)
            {
                _window.ArriveWithLightning(suppressDefaultArrivalMessage: true);
            }

            ShowWakeTranscript(rawText);

            if (isWakeTriggered && string.IsNullOrEmpty(commandText))
            {
                _soundService.Play(SoundEffect.WakePing);
                _bubbleService.Show(CapriPhrases.Listening, "[CAPRI//LISTEN]", "ACTIVE", 5, SpeechBubblePriority.Command);
            }
            else if (!string.IsNullOrEmpty(commandText))
            {
                _commandDispatcher.Execute(commandText);
            }
        });
    }

    private void ShowWakeTranscript(string rawText)
    {
        if (_isShuttingDown || _disposed) return;
        _isWakeSessionActive = true;
        SyncTranscriptWindowState();
        _windowHost.SetTranscriptText(rawText);
        _transcriptHideTimer.Stop();
        _transcriptHideTimer.Start();
    }

    private void OnSpeechStatusReported(string msg, string status)
    {
        _bubbleService.Show(msg, "[CAPRI//VOICE]", status, 3, SpeechBubblePriority.Ambient);

        if (string.Equals(status, "READY", StringComparison.OrdinalIgnoreCase))
            _isSpeechListening = true;
        else if (status is "WARN" or "ERROR")
            _isSpeechListening = false;

        if (_dispatcher.IsAvailable)
            _ = _dispatcher.BeginInvoke(SyncTranscriptWindowState);
    }

    public void SetCharacterOnScreen(bool isOnScreen)
    {
        _isCharacterOnScreen = isOnScreen;
        SyncTranscriptWindowState();
    }

    public void UpdateTranscriptPosition(double petLeft, double petTop, double petWidth, double petHeight)
    {
        _lastTranscriptAnchor = (petLeft, petTop, petWidth, petHeight);
        _windowHost.UpdateTranscriptPosition(petLeft, petTop, petWidth, petHeight);
    }

    private void SyncTranscriptWindowState()
    {
        if (!_dispatcher.IsAvailable || _disposed) return;

        bool shouldShow = !_isShuttingDown && _isCharacterOnScreen && _isSpeechListening && _isWakeSessionActive;
        if (shouldShow)
        {
            string engineLabel = _settings.SpeechEngine switch
            {
                SpeechRecognitionEngine.Sherpa => "SHERPA",
                SpeechRecognitionEngine.GigaAM => "GIGAAM-V4",
                _ => throw new ArgumentOutOfRangeException(nameof(_settings.SpeechEngine), _settings.SpeechEngine, "Неизвестный движок распознавания речи.")
            };
            _windowHost.ShowTranscript(engineLabel, _lastTranscriptAnchor);
        }
        else
        {
            _windowHost.HideTranscript();
        }
    }

    private void StopSpeechRecognition()
    {
        _isSpeechListening = false;
        _isWakeSessionActive = false;
        _transcriptHideTimer.Stop();
        SyncTranscriptWindowState();
        _speechCts?.Cancel();
        _speechCts?.Dispose();
        _speechCts = null;
        if (_speechService != null)
        {
            _speechService.SpeechRecognized -= OnSpeechRecognized;
            _speechService.StatusReported -= OnSpeechStatusReported;
            _speechService.Dispose();
            _speechService = null;
        }
    }

    private void StartSpeechRecognition(SpeechRecognitionEngine engine)
    {
        StopSpeechRecognition();

        _speechCts = new CancellationTokenSource();
        CancellationToken ct = _speechCts.Token;

        int deviceNumber = AudioInputDeviceHelper.ResolveDeviceIndex(_settings.MicrophoneDeviceName);
        float micGain = SpeechAudioPipeline.ClampMicrophoneGain(_settings.MicrophoneGain);
        ISpeechRecognitionService service = _speechFactory.Create(engine, deviceNumber, micGain);

        service.StatusReported += OnSpeechStatusReported;
        service.SpeechRecognized += OnSpeechRecognized;
        _speechService = service;

        _ = Task.Run(async () =>
        {
            try { await service.InitializeAndStartAsync(ct); }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested && !_isShuttingDown && !_disposed)
                {
                    _bubbleService.Show(CapriPhrases.VoiceModuleError(ex.Message), "[CAPRI//ERROR]", "FAIL", 4);
                }
            }
        }, ct);
    }

    private void OpenCommandTerminalWindow() =>
        _windowHost.ShowOrActivateTerminalWindow(ExecuteTerminalCommand, _soundService);

    private bool ExecuteTerminalCommand(string rawCommand)
    {
        _window.ResetIdleTimer();
        ScheduleNextSelfReminder();
        if (_window.IsDeparted) _window.ArriveWithLightning();

        string commandToExecute = rawCommand.Trim();
        if (_wakeWordDetector.ProcessInput(commandToExecute, out string? extracted, out _)
            && !string.IsNullOrWhiteSpace(extracted))
        {
            commandToExecute = extracted;
        }

        return _commandDispatcher.Execute(commandToExecute);
    }

    private void WriteToCommandTerminal(string text)
    {
        _dispatcher.Invoke(() =>
        {
            OpenCommandTerminalWindow();
            _windowHost.AppendTerminalOutput(text);
        });
    }

    private void OnAutoCheckUpdatesChanged(bool enabled)
    {
        _settings.AutoCheckUpdates = enabled;
        SaveSettings();
    }

    private void OnAutoDownloadUpdatesChanged(bool enabled)
    {
        _settings.AutoDownloadUpdates = enabled;
        SaveSettings();
    }

    private async Task CheckForUpdatesOnStartupAsync()
    {
#if !DEBUG
        if (!UpdateService.ShouldAutoCheck(_settings, DateTime.UtcNow)) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4));
            var update = await _updateService.CheckForUpdatesAsync(_appVersion, _settings.SkippedUpdateVersion);
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            SaveSettings();
            if (update != null && !_isShuttingDown && !_disposed && _dispatcher.IsAvailable)
            {
                if (_settings.AutoDownloadUpdates)
                {
                    await AutoDownloadAndInstallAsync(update);
                }
                else
                {
                    _dispatcher.Invoke(() =>
                    {
                        if (!_isShuttingDown && !_disposed) NotifyAboutAvailableUpdate(update);
                    });
                }
            }
        }
        catch
        {
            // Фоновая проверка при старте не должна мешать работе приложения
        }
#else
        await Task.CompletedTask;
#endif
    }

    private async Task<string> CheckForUpdatesManualAsync()
    {
        try
        {
            var update = await _updateService.CheckForUpdatesAsync(_appVersion, _settings.SkippedUpdateVersion, ignoreSkipped: true);
            if (_isShuttingDown || _disposed) return string.Empty;
            _settings.LastUpdateCheckUtc = DateTime.UtcNow;
            SaveSettings();
            if (update == null) return CapriPhrases.UpdateLatestVersion;

            _pendingUpdateInfo = update;
            ShowUpdateDialog(update);
            return CapriPhrases.UpdateFound(update.TagName);
        }
        catch
        {
            return CapriPhrases.UpdateCheckFailed;
        }
    }

    private void NotifyAboutAvailableUpdate(UpdateInfo update)
    {
        _pendingUpdateInfo = update;
        (string title, string message) = CapriPhrases.GetUpdateNotification(update.TagName, _rand);
        if (!_trayService.ShowBalloonNotification(title, message)) ShowUpdateDialog(update);
    }

    private void OpenPendingUpdateDialog()
    {
        if (_pendingUpdateInfo != null && !_isShuttingDown && !_isAutoUpdating)
            ShowUpdateDialog(_pendingUpdateInfo);
    }

    private void ShowUpdateDialog(UpdateInfo update)
    {
        _windowHost.ShowOrActivateUpdateDialog(
            update,
            _updateService,
            _urlOpener,
            _soundService,
            skipped => { _settings.SkippedUpdateVersion = skipped; SaveSettings(); },
            PrepareForUpdateRestart);
    }

    private void PrepareForUpdateRestart()
    {
        _window.AllowImmediateClose();
        _trayService.Dispose();
    }

    private async Task AutoDownloadAndInstallAsync(UpdateInfo update)
    {
        if (_isAutoUpdating || _isShuttingDown || _disposed) return;
        _isAutoUpdating = true;
        _pendingUpdateInfo = null;
        try
        {
            if (_dispatcher.IsAvailable)
            {
                _dispatcher.Invoke(() =>
                {
                    if (_isShuttingDown || _disposed) return;
                    _bubbleService.Show(
                        CapriPhrases.AutoUpdateDownloading(update.TagName),
                        "[CAPRI//OTA]", "AUTO", 4, SpeechBubblePriority.Normal);
                });
            }

            string zipPath = await _updateService.DownloadUpdateAsync(update);
            if (_isShuttingDown || _disposed || !_dispatcher.IsAvailable) return;

            _dispatcher.Invoke(() =>
            {
                if (_isShuttingDown || _disposed) return;
                _bubbleService.Show(
                    CapriPhrases.AutoUpdateInstalling(update.TagName),
                    "[CAPRI//OTA]", "DONE", 3, SpeechBubblePriority.Normal);
            });
            await _updateService.PrepareUpdateAsync(zipPath);
            if (_isShuttingDown || _disposed || !_dispatcher.IsAvailable) return;
            _dispatcher.Invoke(() =>
            {
                if (_isShuttingDown || _disposed) return;
                _updateService.ApplyUpdateAndRestart(zipPath, PrepareForUpdateRestart, _windowHost.ShutdownApplication);
            });
        }
        catch (Exception)
        {
            // Тихая загрузка сорвалась — отдаём решение пользователю через обычный диалог.
            if (!_isShuttingDown && !_disposed && _dispatcher.IsAvailable)
            {
                _dispatcher.Invoke(() =>
                {
                    if (!_isShuttingDown && !_disposed) ShowUpdateDialog(update);
                });
            }
        }
        finally
        {
            _isAutoUpdating = false;
        }
    }
}
