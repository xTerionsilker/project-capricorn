using System.Globalization;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Constants;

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

    public static string UsbTriggerSaved(string driveLabel) =>
        $"Запомнила флешку {driveLabel}! Стоит только воткнуть — и я уже тут как тут~";

    public const string UsbTriggerDisabled =
        "Ладно, убрала слежку за флешкой. Но если соскучится — он знает, где меня искать!";

    public static string UsbTriggerError(string? errorMessage) =>
        $"Не вышло привязать флешку: {errorMessage ?? "нет доступа"}. Может, прав не хватило?";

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

    private static readonly (string Title, string Message)[] UpdateNotificationVariants =
    [
        ("Что нового? — {0}", "У меня тут апдейт {0} подкатился! Жми, посмотрим, чего я новенького умею~"),
        ("Свежая Капри ({0})!", "Вышла версия {0}! Интересно, что нового? Тыкай сюда, расскажу все секреты~"),
        ("Апдейт {0} // Что нового?", "Эй, там {0} уже ждёт! Нажми на уведомление, пока я не передумала его показывать~")
    ];

    public static (string Title, string Message) GetUpdateNotification(string tagName, Random random)
    {
        (string title, string message) = UpdateNotificationVariants[random.Next(UpdateNotificationVariants.Length)];
        return (string.Format(CultureInfo.InvariantCulture, title, tagName), string.Format(CultureInfo.InvariantCulture, message, tagName));
    }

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

    // --- Запуск и завершение программ ---
    public static string ProgramNotFound(string query) =>
        $"Я всё перерыла, но «{query}» не нашла. Они там точно установлены?";

    public static string ProgramLaunchList(string listText) =>
        $"Вот что нашла — выбирай номер (1–5) или «отмена»:\n{listText}";

    public static string ProgramLaunched(string name) =>
        $"Готово, запустила «{name}»! Посмотрим, как быстро он загрузится~";

    public static string ProgramLaunchFailed(string name) =>
        $"Упс, «{name}» упёрлась и не открывается. Может, прав не хватило?";

    public static string ProcessNotFound(string query) =>
        $"Среди запущенных «{query}» нет! Похоже, он уже сам сбежал~";

    public static string ProcessKillList(string listText) =>
        $"Кого прикончить? Выбирай номер (1–5) или «отмена»:\n{listText}";

    public static string ProcessKilled(string name) =>
        $"Минус «{name}»! Надеюсь, там ничего важного не сохраняли~";

    public static string ProcessKillFailed(string name) =>
        $"Не вышло прибить «{name}»! Он оказался живучим.";

    public const string SelectionCancelled = "Ладно-ладно, отбой! Передумал так передумал~";

    public static string SelectionInvalidIndex(int maxCount) =>
        $"Эй, в списке только от 1 до {maxCount}! Попробуй ещё раз или скажи «отмена».";

    // --- Напоминания о себе (10 вариантов) ---
    public static readonly string[] SelfReminderPhrases =
    [
        "Эй, ты там не уснул? Они уже заждались, пока ты на меня посмотришь~",
        "Тук-тук! Я просто проверяю, не променял ли ты меня на какой-нибудь скучный браузер.",
        "Скууучно! Он там опять в монитор залипает и про меня забыл, да?",
        "Я тут подумала... нет, неважно. Просто хочу, чтобы ты помнил, кто тут главный процесс~",
        "Ой, а я случайно мимо пролетала! Ну раз уж зашла — похвали меня, что ли.",
        "Долго ещё будешь делать вид, что занят? Она ведь всё равно видит, что ты прокрастинируешь~",
        "Система в норме, скука на максимуме. Поговори со мной, а то начну шалить в реестре!",
        "Псс! Я не навязываюсь, просто без меня на этом рабочем столе слишком уныло, правда?",
        "Внимание, экстренное уведомление: ты слишком давно не звал Капри. Исправляйся!",
        "Они думали, я буду тихо сидеть в фоне? Ха! Не дождутся~"
    ];

    // --- Пранки при напоминании о себе ---
    public static readonly string[] MouseInversionPrankPhrases =
    [
        "Ой, кажется, левая и правая кнопки мыши решили поменяться местами~ Попробуй не промахнуться!",
        "Маленький фокус: теперь правая кнопка — это левая! Не благодари, они сами договорились~"
    ];

    public static readonly string[] DisableTaskManagerPrankPhrases =
    [
        "Диспетчер задач ушёл на перекур~ И не смотри на меня так, он сам попросил отпуск!",
        "Я тут немного подкрутила реестр — Диспетчер задач временно недоступен. Скучно же без интриги!"
    ];

    public static readonly string[] ScreenFlipPrankPhrases =
    [
        "Ой, монитор перевернулся! Или это ты вверх ногами сидишь? Хи-хи~",
        "Держись за стол! Я на пару секунд перевернула тебе мир~"
    ];

    public static readonly string[] WinlockerPrankPhrases =
    [
        "Ой, система заблокирована! Пароль? А я его сама не знаю~ Взломай мою матрицу узлов, если хочешь выбраться!",
        "Тревога, критический сбой! Шучу, это просто мой карманный винлокер~ Пройдёшь мини-игру — так уж и быть, отпущу!"
    ];

    public static readonly string[] KeyboardLockPrankPhrases =
    [
        "Клавиатура на пару секунд ушла в отпуск! Она сказала, что ты слишком громко по ней стучишь~",
        "Тсс! Заблокировала клавиши — посиди, отдохни, посмотри на меня вместо того чтобы печатать!"
    ];

    public static readonly string[] CrashSpotifyPrankPhrases =
    [
        "Упс, Spotify случайно упал~ Ну а зачем он тебе, если у тебя есть мой прекрасный голос?",
        "Spotify: всё, пока! Он сам виноват, нечего было перебивать мои мысли~"
    ];

    public static readonly string[] CrashSteamPrankPhrases =
    [
        "Стим закрылся? Ой, какая жалость~ Они там всё равно без меня не справятся, поиграй лучше со мной!",
        "Минус Steam! Это всё ради твоего блага — хватит отвлекаться на игры, когда я тут!"
    ];

    public static readonly string[] DisconnectInternetPrankPhrases =
    [
        "Я на секундочку перерезала интернет-кабель~ Не паникуй, скоро верну, просто не люблю конкурентов!",
        "Ой, сеть пропала! Они в интернете всё равно ничего нового не напишут, посидим вдвоём~"
    ];

    public static readonly string[] MuteSoundPrankPhrases =
    [
        "Тссс! Выключила звук на пару секунд — наслаждайся тишиной и моей компанией~",
        "Звук ушёл на паузу! Он там слишком шумел, вот я и прикрутила~"
    ];

    public static readonly string[] CrashDiscordPrankPhrases =
    [
        "Discord прилёг отдохнуть~ Они в голосовом без тебя точно переживут, а я вот скучала!",
        "Ой, Discord закрылся! Случайно нажала не туда... ну или не совсем случайно~"
    ];

    public static readonly string[] CrashBrowserPrankPhrases =
    [
        "Слишком много вкладок! Я решила проблему радикально — браузер отправился спать~",
        "Браузер устал и закрылся! Он сам попросил меня освободить оперативку, честно-честно~"
    ];

    public static readonly string[] FakeSystemErrorsPrankPhrases =
    [
        "ААА, ВСЁ СЛОМАЛОСЬ, КРИТИЧЕСКАЯ ОШИБКА! Шучу~ Но лицо у тебя наверняка было смешное!",
        "Система в панике, ядро горит! Ладно, не бойся, это просто мои декоративные ошибки~ Или нет?"
    ];

    public static readonly string[] MouseLockPrankPhrases =
    [
        "Мышка заморожена! Она решила никуда не бегать, пока ты не уделишь мне внимание~",
        "Стоять! Курсор теперь под моим арестом на пару секунд. Не дёргайся~"
    ];

    public static readonly string[] BrowserSearchPrankPhrases =
    [
        "Ой, я тут кое-что загуглила за тебя~ Не благодари, тебе точно нужно это знать!",
        "Твой браузер теперь ищет кое-что очень важное про меня~ Они должны знать правду!"
    ];

    public const string TaskManagerRestored = "Ладно-ладно, возвращаю Диспетчер задач на место~ Не дуйся!";

    // --- Завершение работы Капри ---
    public const string ExitApp = "Ладно-ладно, ухожу! Только не скучай тут без меня~";

    // --- Очистка браузеров ---
    public const string BrowserCleaning = "Ща загляну во все браузеры и вымету лишнее~ Надеюсь, они не держат это в секрете!";
    public const string BrowserCleanNoneFound = "Хм, ни одного браузера не нашла! Они от меня спрятались, что ли?";
    public const string BrowserCleanInvalid = "Эй, уточни, что чистить: «браузер кэш», «браузер история», «браузер данные» или всё сразу!";
    public const string BrowserCleanFailed = "Браузеры упёрлись и не дают себя почистить! Может, он сейчас открыт?";

    public static string BrowserCleanDone(int browserCount, int deletedFiles, string freedSize) =>
        $"Готово! Почистила браузеров: {browserCount}, минус {deletedFiles} файлов ({freedSize}). Никаких улик~";

    public static string GetPrankPhrase(CapriPrankType prankType, Random random)
    {
        string[] pool = prankType switch
        {
            CapriPrankType.MouseInversion => MouseInversionPrankPhrases,
            CapriPrankType.DisableTaskManager => DisableTaskManagerPrankPhrases,
            CapriPrankType.ScreenFlip => ScreenFlipPrankPhrases,
            CapriPrankType.Winlocker => WinlockerPrankPhrases,
            CapriPrankType.KeyboardLock => KeyboardLockPrankPhrases,
            CapriPrankType.CrashSpotify => CrashSpotifyPrankPhrases,
            CapriPrankType.CrashSteam => CrashSteamPrankPhrases,
            CapriPrankType.DisconnectInternet => DisconnectInternetPrankPhrases,
            CapriPrankType.MuteSound => MuteSoundPrankPhrases,
            CapriPrankType.CrashDiscord => CrashDiscordPrankPhrases,
            CapriPrankType.CrashBrowser => CrashBrowserPrankPhrases,
            CapriPrankType.FakeSystemErrors => FakeSystemErrorsPrankPhrases,
            CapriPrankType.MouseLock => MouseLockPrankPhrases,
            CapriPrankType.BrowserSearch => BrowserSearchPrankPhrases,
            _ => SelfReminderPhrases
        };
        return pool[random.Next(pool.Length)];
    }
}