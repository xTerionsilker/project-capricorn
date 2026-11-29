using System.Diagnostics;

namespace ProjectCapricorn.Services;

public class CommandDispatcher
{
    private readonly SpotifyMediaService _spotify;
    private readonly SpeechBubbleService _bubble;
    private readonly SoundService? _sound;
    private readonly Action<string> _openUrl;
    private readonly Func<Task<string>>? _checkUpdates;
    private readonly RegistryAuditService _registryAudit;
    private readonly TempCleanupService _tempCleanup;
    private readonly ISystemVolumeService _volume;
    private readonly ISystemPowerService _power;
    private readonly Action<string>? _onDetailedOutput;

    private static readonly string[] PauseAliases =
        ["пауза", "стоп", "останови", "останови музыку", "приостанови", "замолчи", "pause", "stop"];

    private static readonly string[] PlayAliases =
        ["играй", "плей", "продолжи", "включи музыку", "запусти", "возобнови", "play", "resume"];

    private static readonly string[] NextAliases =
        ["следующий", "следующий трек", "следующая песня", "дальше", "вперед", "скип", "next", "skip"];

    private static readonly string[] PrevAliases =
        ["предыдущий", "предыдущий трек", "предыдущая песня", "назад", "верни", "previous", "prev", "back"];

    private static readonly string[] GoogleSearchPrefixes =
        ["гугл ", "загугли ", "погугли ", "найди в гугле ", "найди в google ", "поиск в гугле ", "google "];

    private static readonly string[] SearchPrefixes =
        ["найди трек ", "найди песню ", "включи трек ", "включи песню ", "найди ", "search "];

    private static readonly string[] UpdateAliases =
        ["обновление", "обнови", "обновись", "проверь обновления", "проверить обновления", "update", "check updates"];

    private static readonly string[] RegistryAliases =
        ["реестр", "проверь реестр", "аудит реестра", "битые пути", "registry"];

    private static readonly string[] CleanupAliases =
        ["отчистить", "очистить", "очистка", "очисти", "удали временные файлы", "clean", "cleanup", "clear temp"];

    private static readonly string[] MuteAliases =
        ["замуть", "замутить", "мут", "выключи звук", "без звука", "тихо", "mute"];

    private static readonly string[] UnmuteAliases =
        ["размуть", "размутить", "анмут", "включи звук", "верни звук", "unmute"];

    private static readonly string[] VolumeUpExactAliases =
        ["громче", "прибавь громкость", "увеличь громкость", "громкость больше", "громкость вверх", "volume up"];

    private static readonly string[] VolumeDownExactAliases =
        ["тише", "убавь громкость", "уменьши громкость", "громкость меньше", "громкость вниз", "volume down"];

    private static readonly string[] VolumeUpPrefixes =
        ["громче на ", "прибавь громкость на ", "увеличь громкость на ", "прибавь на ", "увеличь на ", "громкость больше на ", "больше на ", "volume up "];

    private static readonly string[] VolumeDownPrefixes =
        ["тише на ", "убавь громкость на ", "уменьши громкость на ", "убавь на ", "уменьши на ", "громкость меньше на ", "меньше на ", "volume down "];

    private static readonly string[] VolumeSetPrefixes =
        ["установи громкость на ", "установи громкость ", "поставь громкость на ", "поставь громкость ", "сделай громкость ", "громкость на ", "громкость ", "volume "];

    private static readonly string[] PowerPrefixes =
        ["питание ", "система ", "power "];

    private const int DefaultVolumeStep = 10;

    public CommandDispatcher(
        SpotifyMediaService spotify,
        SpeechBubbleService bubble,
        SoundService? sound = null,
        Action<string>? openUrl = null,
        Func<Task<string>>? checkUpdates = null,
        RegistryAuditService? registryAudit = null,
        TempCleanupService? tempCleanup = null,
        Action<string>? onDetailedOutput = null,
        ISystemVolumeService? volume = null,
        ISystemPowerService? power = null)
    {
        _spotify = spotify;
        _bubble = bubble;
        _sound = sound;
        _openUrl = openUrl ?? OpenUrlInBrowser;
        _checkUpdates = checkUpdates;
        _registryAudit = registryAudit ?? new RegistryAuditService();
        _tempCleanup = tempCleanup ?? new TempCleanupService();
        _onDetailedOutput = onDetailedOutput;
        _volume = volume ?? new SystemVolumeService();
        _power = power ?? new SystemPowerService();
    }

    public bool Execute(string commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
        {
            return false;
        }

        string trimmed = commandText.Trim();
        string cmd = trimmed.ToLowerInvariant();

        if (PauseAliases.Contains(cmd))
        {
            _spotify.Pause();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPaused, "[CMD::PAUSE]", "DONE", 3);
            return true;
        }

        if (PlayAliases.Contains(cmd))
        {
            _spotify.Play();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPlayed, "[CMD::PLAY]", "DONE", 3);
            return true;
        }

        if (NextAliases.Contains(cmd))
        {
            _spotify.NextTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaNext, "[CMD::NEXT]", "DONE", 3);
            return true;
        }

        if (PrevAliases.Contains(cmd))
        {
            _spotify.PreviousTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.MediaPrev, "[CMD::PREV]", "DONE", 3);
            return true;
        }

        if (UpdateAliases.Contains(cmd))
        {
            if (_checkUpdates == null)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show(CapriPhrases.UpdateUnavailable, "[CMD::UPDATE]", "UNAVAILABLE", 3);
                return false;
            }

            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.UpdateChecking, "[CMD::UPDATE]", "CHECKING", 3);
            _ = RunUpdateCheckAsync();
            return true;
        }

        if (RegistryAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.RegistryScanning, "[CMD::REGISTRY]", "SCANNING", 3);
            _ = RunRegistryAuditAsync();
            return true;
        }

        if (CleanupAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show(CapriPhrases.TempCleaning, "[CMD::CLEANUP]", "CLEANING", 3);
            _ = RunTempCleanupAsync();
            return true;
        }

        if (TryHandleVolumeCommand(cmd, out bool volumeHandled))
        {
            return volumeHandled;
        }

        if (TryHandlePowerCommand(cmd, out bool powerHandled))
        {
            return powerHandled;
        }
        foreach (var prefix in GoogleSearchPrefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string query = trimmed[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    string url = $"https://www.google.com/search?q={Uri.EscapeDataString(query)}";
                    try
                    {
                        _openUrl(url);
                        _sound?.Play(SoundEffect.CmdOk);
                        _bubble.Show(CapriPhrases.GoogleSearch(query), "[CMD::GOOGLE]", "BROWSER", 4);
                    }
                    catch
                    {
                        _sound?.Play(SoundEffect.CmdError);
                        _bubble.Show(CapriPhrases.GoogleSearchFailed(query), "[CMD::ERROR]", "FAILED", 4);
                    }
                    return true;
                }
            }
        }

        foreach (var prefix in SearchPrefixes)
        {
            if (cmd.StartsWith(prefix, StringComparison.Ordinal))
            {
                string query = cmd[prefix.Length..].Trim();
                if (!string.IsNullOrEmpty(query))
                {
                    bool ok = _spotify.SearchAndPlay(query);
                    string badge = _spotify.Provider == Models.MusicProvider.YouTubeMusic ? "YT MUSIC" : "SPOTIFY";
                    if (ok)
                    {
                        _sound?.Play(SoundEffect.CmdOk);
                        _bubble.Show(CapriPhrases.MusicSearch(query, _spotify.Provider), "[CMD::SEARCH]", badge, 4);
                    }
                    else
                    {
                        _sound?.Play(SoundEffect.CmdError);
                        _bubble.Show(CapriPhrases.MusicSearchFailed(query, _spotify.Provider), "[CMD::ERROR]", "FAILED", 4);
                    }
                    return true;
                }
            }
        }

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show(CapriPhrases.UnknownCommand(commandText), "[CMD::UNKNOWN]", "RETRY", 3);
        return false;
    }

    private async Task RunUpdateCheckAsync()
    {
        if (_checkUpdates == null) return;
        try
        {
            string status = await _checkUpdates();
            _bubble.Show(status, "[CMD::UPDATE]", "DONE", 4);
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.UpdateCheckFailed, "[CMD::UPDATE]", "FAILED", 4);
        }
    }

    private static void OpenUrlInBrowser(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private async Task RunRegistryAuditAsync()
    {
        try
        {
            var issues = await _registryAudit.ScanAsync();
            if (issues.Count == 0)
            {
                _bubble.Show(CapriPhrases.RegistryClean, "[CMD::REGISTRY]", "CLEAN", 4);
                _onDetailedOutput?.Invoke("[REGISTRY_AUDIT] Проблемных путей не обнаружено.");
                return;
            }

            _bubble.Show(CapriPhrases.RegistryIssuesFound(issues.Count), "[CMD::REGISTRY]", "FOUND", 5);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[REGISTRY_AUDIT] Найдено записей: {issues.Count}");
            foreach (var issue in issues)
            {
                string tag = issue.Kind switch
                {
                    RegistryIssueKind.BrokenPath => "BROKEN",
                    RegistryIssueKind.AnomalousPath => "ANOMALY",
                    _ => "JUNK"
                };
                sb.AppendLine($"  [{tag}] {issue.RegistryPath}\\{issue.ValueName}");
                sb.AppendLine($"          Значение: {issue.RawValue}");
                sb.AppendLine($"          Причина:  {issue.Reason}");
            }
            _onDetailedOutput?.Invoke(sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.RegistryFailed, "[CMD::REGISTRY]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[REGISTRY_AUDIT::ERR] {ex.Message}");
        }
    }

    private async Task RunTempCleanupAsync()
    {
        try
        {
            var result = await _tempCleanup.CleanAsync();
            string freed = TempCleanupService.FormatSize(result.FreedBytes);
            _bubble.Show(
                CapriPhrases.TempCleanupDone(result.DeletedFiles, freed),
                "[CMD::CLEANUP]",
                "DONE",
                5);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[TEMP_CLEANUP] Освобождено: {freed}");
            sb.AppendLine($"  Удалено файлов: {result.DeletedFiles}, папок: {result.DeletedDirectories}, пропущено (занято): {result.SkippedEntries}");
            foreach (string dir in result.TargetDirectories)
            {
                sb.AppendLine($"  Каталог: {dir}");
            }
            _onDetailedOutput?.Invoke(sb.ToString().TrimEnd());
        }
        catch (Exception ex)
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.TempCleanupFailed, "[CMD::CLEANUP]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[TEMP_CLEANUP::ERR] {ex.Message}");
        }
    }

    private bool TryHandleVolumeCommand(string cmd, out bool result)
    {
        result = false;
        try
        {
            if (MuteAliases.Contains(cmd))
            {
                _volume.SetMute(true);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeMuted, "[CMD::VOLUME]", "MUTED", 3);
                result = true;
                return true;
            }

            if (UnmuteAliases.Contains(cmd))
            {
                _volume.SetMute(false);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeUnmuted(_volume.GetVolumePercent()), "[CMD::VOLUME]", "UNMUTED", 3);
                result = true;
                return true;
            }

            if (VolumeUpExactAliases.Contains(cmd))
            {
                int level = _volume.ChangeVolume(DefaultVolumeStep);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeLevel(level), "[CMD::VOLUME]", "UP", 3);
                result = true;
                return true;
            }

            if (VolumeDownExactAliases.Contains(cmd))
            {
                int level = _volume.ChangeVolume(-DefaultVolumeStep);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeLevel(level), "[CMD::VOLUME]", "DOWN", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeUpPrefixes, out int upDelta))
            {
                int level = _volume.ChangeVolume(upDelta);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeIncreased(level), "[CMD::VOLUME]", "UP", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeDownPrefixes, out int downDelta))
            {
                int level = _volume.ChangeVolume(-downDelta);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeDecreased(level), "[CMD::VOLUME]", "DOWN", 3);
                result = true;
                return true;
            }

            if (TryMatchVolumePercentPrefix(cmd, VolumeSetPrefixes, out int target))
            {
                int level = _volume.SetVolume(target);
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.VolumeSet(level), "[CMD::VOLUME]", "SET", 3);
                result = true;
                return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.VolumeFailed, "[CMD::VOLUME]", "FAILED", 3);
            result = false;
            return true;
        }

        return false;
    }

    private static bool TryMatchVolumePercentPrefix(string cmd, string[] prefixes, out int percent)
    {
        foreach (string prefix in prefixes)
        {
            if (cmd.StartsWith(prefix, StringComparison.Ordinal))
            {
                string arg = cmd[prefix.Length..].Trim();
                if (SystemVolumeService.TryParsePercent(arg, out percent))
                {
                    return true;
                }
            }
        }
        percent = 0;
        return false;
    }

    private bool TryHandlePowerCommand(string cmd, out bool result)
    {
        result = false;
        string? arg = null;

        if (cmd is "питание" or "power")
        {
            arg = string.Empty;
        }
        else
        {
            foreach (string prefix in PowerPrefixes)
            {
                if (cmd.StartsWith(prefix, StringComparison.Ordinal))
                {
                    arg = cmd[prefix.Length..].Trim();
                    break;
                }
            }
        }

        if (arg == null) return false;

        try
        {
            switch (arg)
            {
                case "выключить" or "выключи" or "выключение" or "shutdown" or "off":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerShutdown, "[CMD::POWER]", "SHUTDOWN", 3);
                    _power.Shutdown();
                    result = true;
                    return true;

                case "перезагрузить" or "перезагрузи" or "перезагрузка" or "ребут" or "restart" or "reboot":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerRestart, "[CMD::POWER]", "RESTART", 3);
                    _power.Restart();
                    result = true;
                    return true;

                case "блокировать" or "заблокировать" or "блокировка" or "заблокируй" or "блок" or "lock":
                    _sound?.Play(SoundEffect.CmdOk);
                    _bubble.Show(CapriPhrases.PowerLock, "[CMD::POWER]", "LOCK", 3);
                    _power.Lock();
                    result = true;
                    return true;

                default:
                    _sound?.Play(SoundEffect.CmdError);
                    _bubble.Show(CapriPhrases.PowerInvalid, "[CMD::POWER]", "INVALID", 4);
                    result = false;
                    return true;
            }
        }
        catch
        {
            _sound?.Play(SoundEffect.CmdError);
            _bubble.Show(CapriPhrases.PowerFailed, "[CMD::POWER]", "FAILED", 3);
            result = false;
            return true;
        }
    }
}
