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

    public CommandDispatcher(
        SpotifyMediaService spotify,
        SpeechBubbleService bubble,
        SoundService? sound = null,
        Action<string>? openUrl = null,
        Func<Task<string>>? checkUpdates = null,
        RegistryAuditService? registryAudit = null,
        TempCleanupService? tempCleanup = null,
        Action<string>? onDetailedOutput = null)
    {
        _spotify = spotify;
        _bubble = bubble;
        _sound = sound;
        _openUrl = openUrl ?? OpenUrlInBrowser;
        _checkUpdates = checkUpdates;
        _registryAudit = registryAudit ?? new RegistryAuditService();
        _tempCleanup = tempCleanup ?? new TempCleanupService();
        _onDetailedOutput = onDetailedOutput;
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
            _bubble.Show("Воспроизведение приостановлено", "[CMD::PAUSE]", "DONE", 3);
            return true;
        }

        if (PlayAliases.Contains(cmd))
        {
            _spotify.Play();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Воспроизведение запущено", "[CMD::PLAY]", "DONE", 3);
            return true;
        }

        if (NextAliases.Contains(cmd))
        {
            _spotify.NextTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Следующий трек", "[CMD::NEXT]", "DONE", 3);
            return true;
        }

        if (PrevAliases.Contains(cmd))
        {
            _spotify.PreviousTrack();
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Предыдущий трек", "[CMD::PREV]", "DONE", 3);
            return true;
        }

        if (UpdateAliases.Contains(cmd))
        {
            if (_checkUpdates == null)
            {
                _sound?.Play(SoundEffect.CmdError);
                _bubble.Show("Проверка обновлений недоступна", "[CMD::UPDATE]", "UNAVAILABLE", 3);
                return false;
            }

            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Проверка обновлений...", "[CMD::UPDATE]", "CHECKING", 3);
            _ = RunUpdateCheckAsync();
            return true;
        }

        if (RegistryAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Сканирование реестра...", "[CMD::REGISTRY]", "SCANNING", 3);
            _ = RunRegistryAuditAsync();
            return true;
        }

        if (CleanupAliases.Contains(cmd))
        {
            _sound?.Play(SoundEffect.CmdOk);
            _bubble.Show("Очистка TEMP и %TEMP%...", "[CMD::CLEANUP]", "CLEANING", 3);
            _ = RunTempCleanupAsync();
            return true;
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
                        _bubble.Show($"Поиск в Google: \"{query}\"", "[CMD::GOOGLE]", "BROWSER", 4);
                    }
                    catch
                    {
                        _sound?.Play(SoundEffect.CmdError);
                        _bubble.Show($"Не удалось открыть Google: \"{query}\"", "[CMD::ERROR]", "FAILED", 4);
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
                    if (ok)
                    {
                        _sound?.Play(SoundEffect.CmdOk);
                        _bubble.Show($"Поиск: \"{query}\"", "[CMD::SEARCH]", "SPOTIFY", 4);
                    }
                    else
                    {
                        _sound?.Play(SoundEffect.CmdError);
                        _bubble.Show($"Не удалось запустить поиск: \"{query}\"", "[CMD::ERROR]", "FAILED", 4);
                    }
                    return true;
                }
            }
        }

        _sound?.Play(SoundEffect.CmdError);
        _bubble.Show($"Команда не распознана: \"{commandText}\"", "[CMD::UNKNOWN]", "RETRY", 3);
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
            _bubble.Show("Не удалось проверить обновления", "[CMD::UPDATE]", "FAILED", 4);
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
                _bubble.Show("Битых и мусорных путей в реестре не найдено", "[CMD::REGISTRY]", "CLEAN", 4);
                _onDetailedOutput?.Invoke("[REGISTRY_AUDIT] Проблемных путей не обнаружено.");
                return;
            }

            _bubble.Show($"Найдено проблемных путей: {issues.Count}. Подробности в терминале", "[CMD::REGISTRY]", "FOUND", 5);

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
            _bubble.Show("Ошибка при сканировании реестра", "[CMD::REGISTRY]", "FAILED", 4);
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
                $"Удалено файлов: {result.DeletedFiles}, освобождено: {freed}",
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
            _bubble.Show("Ошибка при очистке TEMP", "[CMD::CLEANUP]", "FAILED", 4);
            _onDetailedOutput?.Invoke($"[TEMP_CLEANUP::ERR] {ex.Message}");
        }
    }
}
