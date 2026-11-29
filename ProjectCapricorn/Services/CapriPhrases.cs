using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Реплики и статусы Капри для вывода в HUD-облачко.
/// </summary>
public static class CapriPhrases
{
    // --- Жизненный цикл и система ---
    public const string BootOnline = "Я в сети! Не скучали без меня? Хотя, кого я спрашиваю~";
    public const string ArriveOnline = "И снова здравствуйте! Они думали, я ушла насовсем?";
    public const string Listening = "Ну, выкладывай. У тебя пять секунд, пока мне не стало скучно~";

    public static string AutoStartError(string? errorMessage) =>
        $"Ой, автозагрузка упёрлась: {errorMessage ?? "нет доступа"}. Похоже, он решил сам решать!";

    public static string VoiceModuleError(string errorMessage) =>
        $"Голосовой модуль словил клин: {errorMessage}. Но я тут ни при чём!";

    // --- Медиа (Spotify / YouTube Music) ---
    public const string MediaPaused = "Тишина в эфире! Он слишком громко играл, правда?";
    public const string MediaPlayed = "Погнали! Она снова крутит твой плейлист~";
    public const string MediaNext = "Скукота, листаем дальше!";
    public const string MediaPrev = "Ой, верни назад! Он там только разогнался!";

    public static string MusicSearch(string query, MusicProvider provider)
    {
        string serviceName = provider == MusicProvider.YouTubeMusic ? "YouTube Music" : "Spotify";
        return $"Ищу «{query}» в {serviceName}... Надеюсь, вкус у тебя не подкачал!";
    }

    public static string MusicSearchFailed(string query, MusicProvider provider)
    {
        string serviceName = provider == MusicProvider.YouTubeMusic ? "YouTube Music" : "Spotify";
        return $"Не вышло найти «{query}». Они там в {serviceName} опять всё спрятали?";
    }

    public static string SpotifySearch(string query) => MusicSearch(query, MusicProvider.Spotify);

    public static string SpotifySearchFailed(string query) => MusicSearchFailed(query, MusicProvider.Spotify);

    // --- Поиск и неизвестные команды ---
    public static string GoogleSearch(string query) =>
        $"Уже гуглю «{query}»! Потом расскажешь, зачем тебе это, ладно?";

    public static string GoogleSearchFailed(string query) =>
        $"Браузер вредничает и не открывает «{query}». Попробуй сам, а?";

    public static string UnknownCommand(string commandText) =>
        $"«{commandText}»? Это вообще на каком? Повтори-ка, только внятно!";

    // --- Обновления (OTA) ---
    public const string UpdateUnavailable = "Обновляться некуда — сервис спит или его вообще нет.";
    public const string UpdateChecking = "Ща гляну, не выкатили ли там свежую версию меня~";
    public const string UpdateLatestVersion = "У тебя уже самая свежая я! Лучше не бывает~";
    public const string UpdateCheckFailed = "Не достучалась до обновлений. Они, наверное, от меня прячутся!";

    public static string UpdateFound(string tagName) =>
        $"Ого, нашлась {tagName}! Обновляемся или оставишь меня старенькой?";

    // --- Аудит реестра и очистка TEMP ---
    public const string RegistryScanning = "Лезу в реестр... Посмотрим, чего он там натворил~";
    public const string RegistryClean = "В реестре чисто! Даже скучно, придраться не к чему.";
    public const string RegistryFailed = "Реестр не дался! Там какая-то ошибка вылезла.";

    public static string RegistryIssuesFound(int count) =>
        $"Ха! Нашла битых путей: {count}. Все подробности скинула в терминал~";

    public const string TempCleaning = "Выметаю мусор из TEMP... Не двигайся, щас будет чисто!";
    public const string TempCleanupFailed = "TEMP упёрся и не чистится. Он точно что-то скрывает!";

    public static string TempCleanupDone(int deletedFiles, string freedSize) =>
        $"Минус {deletedFiles} файлов, освободила {freedSize}! Можешь не благодарить~";

    // --- Громкость ПК ---
    public const string VolumeMuted = "Тсс! Вырубила звук. Пусть теперь пошепчет~";
    public const string VolumeFailed = "Не вышло покрутить громкость. Он там сам по себе, что ли?";

    public static string VolumeUnmuted(int percent) =>
        $"Звук вернулся ({percent}%)! Не оглохни там~";

    public static string VolumeLevel(int level) =>
        $"Громкость теперь {level}%. Нормально или ещё подкрутить?";

    public static string VolumeIncreased(int level) =>
        $"Сделала погромче — {level}%! Пусть соседи тоже послушают~";

    public static string VolumeDecreased(int level) =>
        $"Прикрутила до {level}%. Так-то поспокойнее будет!";

    public static string VolumeSet(int level) =>
        $"Выставила ровно {level}%! Люблю, когда всё по-моему~";

    // --- Питание ПК ---
    public const string PowerShutdown = "Выключаемся! Пока-пока, не скучай в темноте~";
    public const string PowerRestart = "Ухожу на перезагрузку! Я мигом, даже не успеешь отдохнуть~";
    public const string PowerLock = "Замок повесила! Никого сюда не пущу, пока тебя нет~";
    public const string PowerInvalid = "Эй, так не пойдёт: скажи «Выключить», «Перезагрузить» или «Блокировать»!";
    public const string PowerFailed = "Питание не слушается! Похоже, он решил остаться с нами~";

    // --- Голосовые движки (STT) ---
    public const string NoMicrophone = "Микрофон не найден! И как, по-твоему, я должна тебя слышать?";

    public const string VoskDownloading = "Качаю модель русской речи (~45 МБ)... Подожди секундочку~";
    public const string VoskModelMissing = "Модель речи пропала! Без неё я глухая, извини уж.";
    public const string VoskInitializing = "Бужу распознаватель... Ща настроится!";
    public const string VoskReady = "Голосовой модуль готов! Ну же, позови меня — «Капри»~";

    public static string VoskDownloadFailed(string errorMessage) =>
        $"Модель не скачалась: {errorMessage}. Они там сервер уронили, что ли?";

    public const string WhisperDownloading = "Тяну Whisper (~57 МБ)... Он тяжёленький, потерпи!";
    public const string WhisperModelMissing = "Модель Whisper потерялась! Распознавание пока отдыхает.";
    public const string WhisperInitializing = "Запускаю Whisper... Ща начнёт подслушивать~";
    public const string WhisperReady = "Whisper на месте! Скажи «Капри», посмотрим, что тебе надо~";

    public static string WhisperError(string errorMessage) =>
        $"Whisper закапризничал: {errorMessage}. Бывает же!";

    public static string WhisperDownloadFailed(string errorMessage) =>
        $"Whisper не захотел качаться: {errorMessage}. Попробуешь ещё?";

    public const string SherpaDownloading = "Загружаю Sherpa-ONNX (RU)... Не уходи далеко~";
    public const string SherpaModelMissing = "Файлы Sherpa-ONNX куда-то делись! Проверь, кто их трогал.";
    public const string SherpaInitializing = "Разогреваю Sherpa-ONNX... Почти готово!";
    public const string SherpaReady = "Sherpa-ONNX в деле! Скажи «Капри», и поехали~";

    public static string SherpaDownloadFailed(string errorMessage) =>
        $"Sherpa упёрлась при загрузке: {errorMessage}. Не судьба?";
}