using System.Collections.Frozen;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Services;

public partial class CommandDispatcher
{
    private static readonly TimeSpan ConfirmationTimeout = TimeSpan.FromSeconds(15);

    private static readonly FrozenSet<string> ConfirmYesAliases = FreezeSet(
        "да", "ага", "угу", "конечно", "давай", "давай да", "да давай",
        "подтверждаю", "подтвердить", "исполняй", "делай", "да делай",
        "ок", "окей", "хорошо");

    private static readonly FrozenSet<string> ConfirmNoAliases = FreezeSet(
        "нет", "неа", "не надо", "не нужно", "отмена", "отменить", "отбой");

    private IReadOnlyList<VoiceIntent>? _fuzzyCatalog;

    private sealed record PendingConfirmation(
        string IntentId,
        string CanonicalAlias,
        string OriginalNormalizedText,
        DateTime ExpiresAtUtc);

    private readonly Lock _confirmLock = new();
    private PendingConfirmation? _pendingConfirmation;

    public bool HasPendingConfirmation
    {
        get
        {
            lock (_confirmLock)
            {
                if (_pendingConfirmation == null) return false;
                if (DateTime.UtcNow <= _pendingConfirmation.ExpiresAtUtc) return true;
                _pendingConfirmation = null;
                return false;
            }
        }
    }

    private bool FuzzyMatchingEnabled => _fuzzyMatchingEnabledProvider?.Invoke() ?? true;

    private IReadOnlyList<VoiceIntent> FuzzyCatalog => _fuzzyCatalog ??= BuildFuzzyCatalog();

    private static IReadOnlyList<VoiceIntent> BuildFuzzyCatalog() =>
    [
        new("pause", "пауза", PauseAliases.ToArray(), VoiceIntentRisk.Safe, ["пауз", "приостанов"]),
        new("play", "играть музыку", PlayAliases.ToArray(), VoiceIntentRisk.Safe, ["игра", "продолж"]),
        new("next", "следующий трек", NextAliases.ToArray(), VoiceIntentRisk.Safe, ["следующ", "скип"]),
        new("prev", "предыдущий трек", PrevAliases.ToArray(), VoiceIntentRisk.Safe, ["предыдущ"]),
        new("update", "проверить обновления", UpdateAliases.ToArray(), VoiceIntentRisk.Safe, ["обнов"]),
        new("performance", "нагрузка системы", PerformanceAliases.ToArray(), VoiceIntentRisk.Safe, ["нагрузк", "телеметр"]),
        new("registry", "проверить реестр", RegistryAliases.ToArray(), VoiceIntentRisk.Safe, ["реестр"]),
        new("cleanup", "очистить временные файлы", CleanupAliases.ToArray(), VoiceIntentRisk.Medium, ["очист", "отчист"]),
        new("exit", "завершить работу Капри", ExitAliases.ToArray(), VoiceIntentRisk.Dangerous),
        new("mute", "выключить звук", MuteAliases.ToArray(), VoiceIntentRisk.Safe, ["мут", "замуть"]),
        new("unmute", "включить звук", UnmuteAliases.ToArray(), VoiceIntentRisk.Safe, ["размуть", "анмут"]),
        new("volumeUp", "громче", VolumeUpExactAliases.ToArray(), VoiceIntentRisk.Safe, ["громче", "громк", "погромче"]),
        new("volumeDown", "тише", VolumeDownExactAliases.ToArray(), VoiceIntentRisk.Safe, ["тише", "потише"]),
        new("focusOn", "включить фокус", FocusOnAliases.ToArray(), VoiceIntentRisk.Safe),
        new("focusOff", "выключить фокус", FocusOffAliases.ToArray(), VoiceIntentRisk.Safe),
        new("focusToggle", "фокус", FocusAliases.ToArray(), VoiceIntentRisk.Safe, ["фокус"]),
        new("browserAll", "очистить браузер", BrowserCleanAllExactAliases.ToArray(), VoiceIntentRisk.Medium),
        new("browserCache", "очистить кэш браузера", BrowserCacheExactAliases.ToArray(), VoiceIntentRisk.Medium),
        new("browserHistory", "очистить историю браузера", BrowserHistoryExactAliases.ToArray(), VoiceIntentRisk.Medium, ["истори"]),
        new("browserAutofill", "очистить данные браузера", BrowserAutofillExactAliases.ToArray(), VoiceIntentRisk.Medium, ["автозаполн"]),
        new("youtubeHome", "открыть ютуб", YouTubeHomeAliases.ToArray(), VoiceIntentRisk.Safe, ["ютуб", "youtube"]),
        new("youtubeHistory", "история ютуба", YouTubeHistoryAliases.ToArray(), VoiceIntentRisk.Safe, ["истори"]),
        new("plannerOpen", "открыть календарь", OpenPlannerAliases.ToArray(), VoiceIntentRisk.Safe, ["календар", "планировщик"]),
        new("reminderList", "мои напоминания", ReminderListAliases.ToArray(), VoiceIntentRisk.Safe, ["напоминан"]),
        new("calendarToday", "что у меня сегодня", CalendarTodayAliases.ToArray(), VoiceIntentRisk.Safe),
        new("calendarTomorrow", "что у меня завтра", CalendarTomorrowAliases.ToArray(), VoiceIntentRisk.Safe),
        new("calendarWeek", "события на неделю", CalendarWeekAliases.ToArray(), VoiceIntentRisk.Safe),
        new("plannerAck", "готово", PlannerAlertAckAliases.ToArray(), VoiceIntentRisk.Safe),
        new("plannerSnooze", "отложить напоминание", PlannerAlertSnoozeAliases.ToArray(), VoiceIntentRisk.Safe),
        new("beloved", "любимая", BelovedAliases.ToArray(), VoiceIntentRisk.Safe),
        new("love", "я тебя люблю", LoveDeclarationAliases.ToArray(), VoiceIntentRisk.Safe),
        new("compliment", "комплимент", ComplimentAliases.ToArray(), VoiceIntentRisk.Safe),
        new("greeting", "приветствие", GreetingAliases.ToArray(), VoiceIntentRisk.Safe),
        new("howareyou", "как дела", HowAreYouAliases.ToArray(), VoiceIntentRisk.Safe),
        new("powerShutdown", "выключить компьютер", ["выключи", "выключить", "выключение"], VoiceIntentRisk.Dangerous),
        new("powerRestart", "перезагрузить компьютер", ["перезагрузи", "перезагрузить", "перезагрузка", "ребут"], VoiceIntentRisk.Dangerous),
        new("powerLock", "заблокировать компьютер", ["заблокируй", "заблокировать", "блокировка"], VoiceIntentRisk.Dangerous)
    ];

    public bool TryHandlePendingConfirmationInput(string? rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput)) return false;

        string[] tokens = FuzzyIntentMatcher.StripFillers(VoiceTextNormalizer.Tokenize(rawInput));
        if (tokens.Length == 0) return false;
        string joined = string.Join(' ', tokens);

        PendingConfirmation? pending;
        lock (_confirmLock)
        {
            if (_pendingConfirmation == null || DateTime.UtcNow > _pendingConfirmation.ExpiresAtUtc)
            {
                _pendingConfirmation = null;
                return false;
            }

            pending = _pendingConfirmation;
        }

        if (ConfirmYesAliases.Contains(joined))
        {
            lock (_confirmLock)
            {
                if (ReferenceEquals(_pendingConfirmation, pending)) _pendingConfirmation = null;
            }

            LearnVoiceAlias(pending.OriginalNormalizedText, pending.CanonicalAlias, pending.IntentId);
            return ExecuteVoiceIntent(pending.IntentId, pending.CanonicalAlias);
        }

        if (ConfirmNoAliases.Contains(joined) || CancelAliases.Contains(joined))
        {
            lock (_confirmLock)
            {
                if (ReferenceEquals(_pendingConfirmation, pending)) _pendingConfirmation = null;
            }

            _sound?.Play(SoundEffect.UiClick);
            _bubble.Show(CapriPhrases.ConfirmCancelled, "[CMD::CONFIRM]", "CANCELLED", 3);
            return true;
        }

        return false;
    }

    private void ClearPendingConfirmation()
    {
        lock (_confirmLock)
        {
            _pendingConfirmation = null;
        }
    }

    private void AskConfirmation(VoiceIntent intent, string canonicalAlias, string originalNormalizedText)
    {
        lock (_confirmLock)
        {
            _pendingConfirmation = new PendingConfirmation(
                intent.Id,
                canonicalAlias,
                originalNormalizedText,
                DateTime.UtcNow + ConfirmationTimeout);
        }

        lock (_selectionLock)
        {
            _pendingSelection = null;
        }

        _sound?.Play(SoundEffect.UiOpen);
        if (intent.Risk == VoiceIntentRisk.Dangerous)
        {
            _bubble.Show(CapriPhrases.ConfirmAskDangerous(intent.DisplayName), "[CMD::CONFIRM]", "CONFIRM?", 6);
        }
        else
        {
            _bubble.Show(
                CapriPhrases.FuzzySuggest(intent.DisplayName, originalNormalizedText),
                "[CMD::CONFIRM]",
                "MEANT?",
                6);
        }
    }

    private bool TryHandleFuzzyCommand(string normalizedCmd, out bool result)
    {
        result = false;
        if (!FuzzyMatchingEnabled) return false;

        string[] tokens = VoiceTextNormalizer.Tokenize(normalizedCmd);
        if (tokens.Length == 0) return false;

        IReadOnlyList<VoiceIntent> catalog = FuzzyCatalog;

        string? learnedIntentId = _voiceAliases?.TryMatch(normalizedCmd);
        if (learnedIntentId != null)
        {
            VoiceIntent? learnedIntent = catalog.FirstOrDefault(intent => intent.Id == learnedIntentId);
            if (learnedIntent != null)
            {
                string canonicalAlias = learnedIntent.Aliases.FirstOrDefault() ?? learnedIntent.DisplayName;
                if (learnedIntent.Risk == VoiceIntentRisk.Dangerous)
                {
                    AskConfirmation(learnedIntent, canonicalAlias, normalizedCmd);
                    result = true;
                    return true;
                }

                if (ExecuteVoiceIntent(learnedIntent.Id, canonicalAlias))
                {
                    result = true;
                    return true;
                }
            }
        }

        FuzzyMatchResult match = FuzzyIntentMatcher.Match(tokens, catalog);
        VoiceIntentMatch? best = match.Best;

        bool confident = best != null
            && best.Score >= FuzzyIntentMatcher.ExecuteConfidence
            && (match.RunnerUp == null
                || best.Score - match.RunnerUp.Score >= FuzzyIntentMatcher.AmbiguityMargin
                || match.RunnerUp.Score < FuzzyIntentMatcher.SuggestConfidence);

        // Громкость с числом («громкост на 50») должен вести префиксный путь с точным значением,
        // а не stem-матч «громче» на шаг по умолчанию.
        bool volumeCommandWithPercent = best is { Intent.Id: "volumeUp" or "volumeDown" }
            && tokens.Any(token => SystemVolumeService.TryParsePercent(token, out _));

        if (confident && !volumeCommandWithPercent && best!.Intent.Risk != VoiceIntentRisk.Dangerous)
        {
            if (ExecuteVoiceIntent(best.Intent.Id, best.MatchedAlias))
            {
                LearnVoiceAlias(normalizedCmd, best.MatchedAlias, best.Intent.Id);
                result = true;
                return true;
            }
        }

        if (TryHandleFuzzyPrefixCommand(tokens, out result)) return true;

        if (best != null && best.Score >= FuzzyIntentMatcher.SuggestConfidence)
        {
            AskConfirmation(best.Intent, best.MatchedAlias, normalizedCmd);
            result = true;
            return true;
        }

        return false;
    }

    private void LearnVoiceAlias(string normalizedCmd, string canonicalAlias, string intentId)
    {
        if (_voiceAliases == null) return;
        if (string.Equals(normalizedCmd, VoiceTextNormalizer.Normalize(canonicalAlias), StringComparison.Ordinal)) return;
        _voiceAliases.Learn(normalizedCmd, intentId);
    }

    private bool ExecuteVoiceIntent(string intentId, string canonicalAlias)
    {
        switch (intentId)
        {
            case "pause": return ExecuteMusicAction(_musicMedia.Pause, CapriPhrases.MediaPaused, "[CMD::PAUSE]");
            case "play": return ExecuteMusicAction(_musicMedia.Play, CapriPhrases.MediaPlayed, "[CMD::PLAY]");
            case "next": return ExecuteMusicAction(_musicMedia.NextTrack, CapriPhrases.MediaNext, "[CMD::NEXT]");
            case "prev": return ExecuteMusicAction(_musicMedia.PreviousTrack, CapriPhrases.MediaPrev, "[CMD::PREV]");
            case "update": return HandleUpdateCommand();
            case "performance": return HandlePerformanceCommand();
            case "registry": return HandleRegistryCommand();
            case "cleanup": return HandleCleanupCommand();
            case "exit":
                _sound?.Play(SoundEffect.CmdOk);
                _bubble.Show(CapriPhrases.ExitApp, "[CMD::EXIT]", "BYE", 2);
                _shutdownApp?.Invoke();
                return true;
            case "mute":
            case "unmute":
            case "volumeUp":
            case "volumeDown":
                return TryHandleVolumeCommand(canonicalAlias, out bool volumeHandled) && volumeHandled;
            case "focusOn":
            case "focusOff":
            case "focusToggle":
                return TryHandleFocusCommand(canonicalAlias, out bool focusHandled) && focusHandled;
            case "browserAll":
            case "browserCache":
            case "browserHistory":
            case "browserAutofill":
                return TryHandleBrowserCleanupCommand(canonicalAlias, out bool browserHandled) && browserHandled;
            case "youtubeHome":
            case "youtubeHistory":
                return TryHandleYouTubeCommand(canonicalAlias, canonicalAlias, out bool youTubeHandled) && youTubeHandled;
            case "plannerOpen":
            case "reminderList":
            case "calendarToday":
            case "calendarTomorrow":
            case "calendarWeek":
            case "plannerAck":
            case "plannerSnooze":
                return TryHandlePlannerCommand(canonicalAlias, canonicalAlias, out bool plannerHandled) && plannerHandled;
            case "beloved":
            case "love":
            case "compliment":
            case "greeting":
            case "howareyou":
                return TryHandleConversationCommand(canonicalAlias, out bool conversationHandled) && conversationHandled;
            case "powerShutdown":
            case "powerRestart":
            case "powerLock":
                return TryHandlePowerCommand("питание " + canonicalAlias, out bool powerHandled) && powerHandled;
            default:
                return false;
        }
    }

    private bool TryHandleFuzzyPrefixCommand(string[] tokens, out bool result)
    {
        result = false;

        if (TryFuzzyPlannerPrefix(tokens, out result)) return true;
        if (TryFuzzyVolumePrefix(tokens, out result)) return true;

        bool handlerResult = false;
        if (TryFuzzySimplePrefix(tokens, LaunchPresetPrefixes, "пресет ", allowEmpty: false,
                synthetic =>
                {
                    bool matched = TryHandleLaunchPresetCommand(synthetic, out bool presetResult);
                    handlerResult = presetResult;
                    return matched;
                }))
        {
            result = handlerResult;
            return true;
        }

        if (TryFuzzySimplePrefix(tokens, GoogleSearchPrefixes, "гугл ", allowEmpty: false,
                synthetic => TryHandleGoogleSearch(synthetic))) { result = true; return true; }

        if (TryFuzzySimplePrefix(tokens, YouTubeSearchPrefixes, "ютуб ", allowEmpty: false,
                synthetic =>
                {
                    bool matched = TryHandleYouTubeCommand(synthetic, synthetic, out bool youTubeResult);
                    handlerResult = youTubeResult;
                    return matched;
                }))
        {
            result = handlerResult;
            return true;
        }

        if (TryFuzzySimplePrefix(tokens, SearchPrefixes, "найди ", allowEmpty: false,
                synthetic => TryHandleMusicSearch(synthetic))) { result = true; return true; }

        if (TryFuzzySimplePrefix(tokens, LaunchPrefixes, "запусти ", allowEmpty: false,
                synthetic =>
                {
                    bool matched = TryHandleLaunchCommand(synthetic, out bool launchResult);
                    handlerResult = launchResult;
                    return matched;
                }))
        {
            result = handlerResult;
            return true;
        }

        if (TryFuzzySimplePrefix(tokens, KillPrefixes, "убей ", allowEmpty: false,
                synthetic =>
                {
                    bool matched = TryHandleKillCommand(synthetic, out bool killResult);
                    handlerResult = killResult;
                    return matched;
                }))
        {
            result = handlerResult;
            return true;
        }

        return false;
    }

    private bool TryFuzzyPlannerPrefix(string[] tokens, out bool result)
    {
        result = false;
        (string[] Prefixes, string CanonicalHead, bool AllowEmpty)[] groups =
        [
            (PlannerAlertSnoozePrefixes, "отложи на ", false),
            (ReminderCreatePrefixes, "напомни ", false),
            (CalendarCreatePrefixes, "создай событие ", false),
            (ReminderDeletePrefixes, "удали напоминание ", true),
            (CalendarDeletePrefixes, "удали событие ", true),
            (ReminderReschedulePrefixes, "перенеси напоминание ", true),
            (ReminderCompletePrefixes, "выполни напоминание ", true)
        ];

        foreach (var (prefixes, canonicalHead, allowEmpty) in groups)
        {
            if (!TryMatchFuzzyPrefix(tokens, prefixes, out int consumed)) continue;
            string[] remainder = tokens[consumed..];
            if (remainder.Length == 0 && !allowEmpty) continue;

            string synthetic = canonicalHead + string.Join(' ', remainder);
            if (TryHandlePlannerCommand(synthetic, synthetic, out result)) return true;
        }

        return false;
    }

    private bool TryFuzzyVolumePrefix(string[] tokens, out bool result)
    {
        result = false;
        (string[] Prefixes, string CanonicalHead)[] groups =
        [
            (VolumeUpPrefixes, "громче на "),
            (VolumeDownPrefixes, "тише на "),
            (VolumeSetPrefixes, "громкость ")
        ];

        foreach (var (prefixes, canonicalHead) in groups)
        {
            if (!TryMatchFuzzyPrefix(tokens, prefixes, out int consumed)) continue;
            string remainder = string.Join(' ', tokens[consumed..]);
            if (remainder.Length == 0 || !SystemVolumeService.TryParsePercent(remainder, out _)) continue;

            string synthetic = canonicalHead + remainder;
            if (TryHandleVolumeCommand(synthetic, out result)) return true;
        }

        return false;
    }

    private bool TryFuzzySimplePrefix(
        string[] tokens,
        string[] prefixes,
        string canonicalHead,
        bool allowEmpty,
        Func<string, bool> handler)
    {
        if (!TryMatchFuzzyPrefix(tokens, prefixes, out int consumed)) return false;
        string[] remainder = tokens[consumed..];
        if (remainder.Length == 0 && !allowEmpty) return false;

        string synthetic = canonicalHead + string.Join(' ', remainder);
        return handler(synthetic);
    }

    private static bool TryMatchFuzzyPrefix(string[] tokens, IReadOnlyList<string> prefixes, out int consumedTokens)
    {
        consumedTokens = 0;
        double bestRank = -1;

        foreach (string prefix in prefixes)
        {
            string[] prefixTokens = VoiceTextNormalizer.Tokenize(prefix);
            if (prefixTokens.Length == 0 || tokens.Length < prefixTokens.Length) continue;

            double similaritySum = 0;
            bool allSimilar = true;
            for (int i = 0; i < prefixTokens.Length; i++)
            {
                if (!VoiceTextNormalizer.TokensSimilar(tokens[i], prefixTokens[i]))
                {
                    allSimilar = false;
                    break;
                }

                similaritySum += VoiceTextNormalizer.TokenSimilarity(tokens[i], prefixTokens[i]);
            }

            if (!allSimilar) continue;

            double rank = prefixTokens.Length * 10 + similaritySum / prefixTokens.Length;
            if (rank > bestRank)
            {
                bestRank = rank;
                consumedTokens = prefixTokens.Length;
            }
        }

        return consumedTokens > 0;
    }
}
