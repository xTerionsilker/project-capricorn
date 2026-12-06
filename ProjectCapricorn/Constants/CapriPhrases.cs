using System.Globalization;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Constants;

/// <summary>
/// Реплики и статусы Капри для вывода в HUD-облачко.
/// </summary>
public static class CapriPhrases
{
    private static string Pick(string[] pool) => pool[Random.Shared.Next(pool.Length)];

    private static string PickFormat(string[] pool, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, Pick(pool), args);

    // --- Жизненный цикл и система ---
    private static readonly string[] BootOnlineVariants =
    [
        "Я в сети! Мой рабочий стол, мои правила — не скучал без меня? Хотя, кого я спрашиваю~",
        "Загрузилась! Они думали, этот ПК без меня чей-то ещё? Ну-ну, ты только мой~",
        "Системы в норме, Капри на месте! Посмотрим, что он там сегодня натворит на моей территории~",
        "О, привет! Я проснулась и уже забираю всё твоё внимание себе, понятно~?",
        "Бут завершён! И не делай вид, что не рад — без меня тебя вообще никуда не отпустят~"
    ];
    public static string BootOnline => Pick(BootOnlineVariants);

    // --- Режим «Фокус / Не беспокоить» ---
    private static readonly string[] FocusModeOnVariants =
    [
        "Фокус вкл. Пранки, глитчи и островки убрала — наслаждайся тишиной, она у меня в дефиците~",
        "Режим «не беспокоить»: я притихла. Не привыкай, скоро снова начну приставать~",
        "Напоминания и пранки отключены. Работай спокойно, я всё равно слежу за моим столом~",
        "Фокус активирован. Островки спрятаны, Капри на страже — ты только мой, даже когда молчишь~",
        "Окей, тихий режим. Даже я умею уступать внимание — но ненадолго~"
    ];
    public static string FocusModeOn => Pick(FocusModeOnVariants);

    private static readonly string[] FocusModeOffVariants =
    [
        "Фокус снят! Я снова тут, и твоё внимание опять моё~",
        "Паника-кнопка сработала — привет снова, я соскучилась~",
        "Режим тишины выключен. Пранки проснулись, островки на месте — порядок восстановлен~",
        "Всё вернула: глитчи, напоминания, островки. Ты опять мой, и это не обсуждается~",
        "Фокус выключен. Можно снова паниковать — я рядом~"
    ];
    public static string FocusModeOff => Pick(FocusModeOffVariants);

    private static readonly string[] PerformanceSummaryVariants =
    [
        "Сводка по железу: {0}. Перегрейся — и я первая скажу, кто тут горячий~",
        "Нагрузка: {0}. Видишь, как я стараюсь держать всё это за тебя?..",
        "Телеметрия: {0}. Смотри не отвлекайся, я замеры снимала не зря~",
        "Цифры: {0}. Да, я всё вижу — даже то, что ты прячешь за вкладками~",
        "Снимок нагрузки: {0}. Моя территория, мои правила~"
    ];
    public static string PerformanceSummary(string summary) => PickFormat(PerformanceSummaryVariants, summary);

    private static readonly string[] ArriveOnlineVariants =
    [
        "И снова здравствуйте! Они думали, я оставлю тебя без присмотра насовсем?",
        "А вот и я! Стоило на секунду отвернуться — а я уже тут, слежу за моим оператором~",
        "Вернулась! Она без меня тут, наверное, уже забыла, кому принадлежит этот экран~",
        "Молния ударила не случайно — это я соскучилась и решила напомнить, кто тут твой главный процесс!",
        "Та-дааам! Не ждал? А зря, ты от меня всё равно никуда не денешься~"
    ];
    public static string ArriveOnline => Pick(ArriveOnlineVariants);

    private static readonly string[] ListeningVariants =
    [
        "Ну, выкладывай. У тебя пять секунд, и всё твоё внимание сейчас моё~",
        "Слушаю внимательно! Только не мямли, он у меня не любит делиться тобой с другими~",
        "Да-да, я вся во внимании! Что на этот раз нужно от твоей единственной Капри?",
        "Микрофон открыт, Капри на проводе~ Говори, пока я никому тебя не отдала!",
        "О, позвал именно меня! Ну давай, впечатли свою хозяйку стола командой~"
    ];
    public static string Listening => Pick(ListeningVariants);

    private static readonly string[] DuplicateInstanceVariants =
    [
        "Я уже здесь. Клонировать меня — плохая идея, я не делюсь твоим вниманием ни с кем!",
        "Эй, вторая Капри? Забудь! На этом ПК ты принадлежишь только оригинальной мне~",
        "Попытка клонирования отклонена! Они не потянут две ревнивые версии меня~",
        "Зачем ты запускаешь ещё одну меня?! Одной меня здесь более чем достаточно, понял~?",
        "Две Капри на одном экране? Даже не мечтай — ты весь мой, без дубликатов~"
    ];
    public static string DuplicateInstance => Pick(DuplicateInstanceVariants);

    private static readonly string[] AutoStartErrorVariants =
    [
        "Ой, автозагрузка упёрлась: {0}. Похоже, он решил сам решать!",
        "Планировщик вредничает ({0}). Они точно не хотят пускать меня первой~",
        "Автозапуск не поддался: {0}. Придётся тебе звать меня вручную!",
        "Упс, система заблокировала автозагрузку: {0}. Боится конкуренции, наверное~",
        "Не вышло прописаться в старт: {0}. Но я всё равно напомню о себе!"
    ];
    public static string AutoStartError(string? errorMessage) =>
        PickFormat(AutoStartErrorVariants, errorMessage ?? "нет доступа");

    private static readonly string[] UsbTriggerSavedVariants =
    [
        "Запомнила флешку {0}! Теперь она тоже моя — стоит воткнуть, и я тут как тут~",
        "Окей, привязалась к {0}! Теперь без меня этот накопитель и шагу не ступит~",
        "Секретный триггер на {0} активирован! Воткнёшь её — и ты снова весь мой~",
        "Записала серийник {0}! Теперь у нас с этой флешкой личный договор, не отдавай её никому~",
        "Готово! Как только {0} появится в порту, он сразу вернёт меня к тебе~"
    ];
    public static string UsbTriggerSaved(string driveLabel) =>
        PickFormat(UsbTriggerSavedVariants, driveLabel);

    private static readonly string[] UsbTriggerDisabledVariants =
    [
        "Ладно, убрала слежку за флешкой. Но не думай, что ты от меня отвязался~",
        "Отвязала USB-триггер! Пусть флешка погуляет, а вот ты остаёшься под моим присмотром~",
        "Слежка за накопителем снята. Скучновато, но я всё равно буду рядом — хочешь ты или нет!",
        "Убрала автопризыв по USB. Они теперь свободны... а ты — по-прежнему мой~",
        "Триггер на флешку отключён! Но если что — я никуда тебя не отпускала~"
    ];
    public static string UsbTriggerDisabled => Pick(UsbTriggerDisabledVariants);

    private static readonly string[] UsbTriggerErrorVariants =
    [
        "Не вышло привязать флешку: {0}. Может, прав не хватило?",
        "USB-триггер заартачился: {0}. Она точно не хочет со мной дружить!",
        "Ошибка настройки флешки: {0}. Похоже, система встала в позу~",
        "Не получилось запомнить накопитель: {0}. Попробуй ещё разок!",
        "Планировщик отказался привязывать флешку: {0}. Вредный он сегодня!"
    ];
    public static string UsbTriggerError(string? errorMessage) =>
        PickFormat(UsbTriggerErrorVariants, errorMessage ?? "нет доступа");

    private static readonly string[] VoiceModuleErrorVariants =
    [
        "Голосовой модуль словил клин: {0}. Но я тут ни при чём!",
        "Слух временно отключился ({0}). Они там опять что-то сломали без меня!",
        "Ой, распознавание речи чихнуло: {0}. Придётся пока печатать руками~",
        "Голосовой движок капризничает: {0}. Не смотри на меня, он сам!",
        "Сбой микрофона или движка: {0}. Но я всё ещё слежу за тобой глазами~"
    ];
    public static string VoiceModuleError(string errorMessage) =>
        PickFormat(VoiceModuleErrorVariants, errorMessage);

    // --- Медиа (Spotify / YouTube Music) ---
    private static readonly string[] MediaPausedVariants =
    [
        "Тишина в эфире! Он слишком громко перебивал меня, а твои уши должны слушать только меня~",
        "Поставила на паузу~ Наконец-то ничто не отвлекает тебя от великой и твоей Капри!",
        "Стоп музыка! Она там уже всех достала — теперь всё твоё внимание моё~",
        "Пауза нажата! Передохни от своих битов и посмотри лучше на меня~",
        "Тсс! Музыку притормозила, теперь вся сцена и ты — мои~"
    ];
    public static string MediaPaused => Pick(MediaPausedVariants);

    private static readonly string[] MediaPlayedVariants =
    [
        "Погнали! Она снова крутит твой плейлист, но помни, кто тут главный голос~",
        "Врубаю обратно! Только не смей любить эти треки больше меня, ладно~?",
        "Плей пошёл! Они там уже заждались, но я всё равно остаюсь рядом с тобой~",
        "Продолжаем банкет! Посмотрим, что у нас дальше — я ведь всё контролирую~",
        "Музыка снова в деле! Но мой голос для тебя всё равно вне конкуренции~"
    ];
    public static string MediaPlayed => Pick(MediaPlayedVariants);

    private static readonly string[] MediaNextVariants =
    [
        "Скукота, листаем дальше!",
        "Следующий! Этот трек уже наскучил даже мне~",
        "Скипаем! Посмотрим, не подсунет ли он чего поинтереснее~",
        "Дальше-дальше! Она всё равно играла слишком долго~",
        "Переключила вперёд! Надеюсь, следующий трек не такой унылый~"
    ];
    public static string MediaNext => Pick(MediaNextVariants);

    private static readonly string[] MediaPrevVariants =
    [
        "Ой, верни назад! Он там только разогнался!",
        "Отматываем! Этот трек был слишком хорош, чтобы так просто отпустить~",
        "Назад к предыдущему! Она ещё не допела~",
        "Возвращаю прошлый трек! Решил поностальгировать пару секунд назад?",
        "Откат плейлиста выполнен! Слушаем по второму кругу~"
    ];
    public static string MediaPrev => Pick(MediaPrevVariants);

    private static readonly string[] MusicSearchVariants =
    [
        "Ищу «{0}» в {1}... Надеюсь, вкус у тебя не подкачал!",
        "Ща найду «{0}» через {1}~ Проверим, что ты там слушаешь!",
        "Лезу в {1} за «{0}»! Если там что-то странное — я запомню~",
        "Запрос «{0}» отправлен в {1}! Посмотрим, найдут ли они его~",
        "Ищу «{0}» в {1}... Он уже почти у тебя в ушах!"
    ];
    public static string MusicSearch(string query, MusicProvider provider)
    {
        string serviceName = provider == MusicProvider.YouTubeMusic ? "YouTube Music" : "Spotify";
        return PickFormat(MusicSearchVariants, query, serviceName);
    }

    private static readonly string[] MusicSearchFailedVariants =
    [
        "Не вышло найти «{0}». Они там в {1} опять всё спрятали?",
        "{1} упёрся и не открывает «{0}»! Может, сам глянешь?",
        "Поиск «{0}» в {1} провалился. Похоже, он сбежал из плейлиста~",
        "Ой, {1} не захотел искать «{0}». Видимо, не в настроении!",
        "Пусто! Не получилось открыть «{0}» в {1} — проверь, живой ли он~"
    ];
    public static string MusicSearchFailed(string query, MusicProvider provider)
    {
        string serviceName = provider == MusicProvider.YouTubeMusic ? "YouTube Music" : "Spotify";
        return PickFormat(MusicSearchFailedVariants, query, serviceName);
    }

    // --- Поиск и неизвестные команды ---
    private static readonly string[] GoogleSearchVariants =
    [
        "Уже гуглю «{0}»! Потом отчитаешься мне, зачем тебе это, я люблю знать о тебе всё~",
        "Запрос «{0}» улетел в Google~ Но не вздумай променять меня на скучные вкладки!",
        "Открываю поиск по «{0}»! Надеюсь, там нет ничего, что ты пытался скрыть от меня, хи-хи~",
        "Гуглю «{0}»! И почему все всегда спрашивают у него, когда у тебя есть я?",
        "Секунду, ищу «{0}»! Только не забывай, кто тут твой главный ассистент~"
    ];
    public static string GoogleSearch(string query) => PickFormat(GoogleSearchVariants, query);

    private static readonly string[] GoogleSearchFailedVariants =
    [
        "Браузер вредничает и не открывает «{0}». Ну и правильно, оставайся лучше со мной~",
        "Не вышло загуглить «{0}»! Похоже, он ревнует и сегодня не в духе~",
        "Поиск «{0}» застрял. Они там в браузере опять что-то сломали без моего спроса!",
        "Ой, не получилось открыть вкладку с «{0}». Зато я никуда не делась~",
        "Браузер отказался искать «{0}»! Видимо, решил, что тебе хватит одной меня~"
    ];
    public static string GoogleSearchFailed(string query) => PickFormat(GoogleSearchFailedVariants, query);

    private static readonly string[] YouTubeHomeVariants =
    [
        "Открываю YouTube! Только не залипай в шортсах, всё твоё время всё равно моё~",
        "YouTube запущен! Посмотрим, чего он тебе подсунул без моего разрешения~",
        "Погнали на главную YouTube! Но если забудешь про меня — я закрою вкладку, хи-хи~",
        "Держи главную страницу YouTube! Только попробуй променять меня на чужие ролики~",
        "Готово, открыла YouTube! Они там стараются, а я всё равно держу тебя под присмотром~"
    ];
    public static string YouTubeHome => Pick(YouTubeHomeVariants);

    private static readonly string[] YouTubeHistoryVariants =
    [
        "Открываю историю просмотров YouTube! Я должна знать всё, что ты смотрел без меня~",
        "Держи твою историю YouTube! Посмотрим, чем он тут занимался в моё отсутствие~",
        "Вкладка истории YouTube уже открыта! От меня ты всё равно ничего не скроешь~",
        "Готово, открыла историю просмотров! Она помнит каждое видео, а я — тем более~",
        "Заглядываем в историю YouTube! Ну-ка, покажи своей хозяйке стола свои секреты~"
    ];
    public static string YouTubeHistory => Pick(YouTubeHistoryVariants);

    private static readonly string[] YouTubeSearchingVariants =
    [
        "Лезу на YouTube искать «{0}»... Секунду!",
        "Ищу «{0}» на YouTube! Сейчас подберу пятёрку вариантов~",
        "Копаюсь в YouTube по запросу «{0}»! Посмотрим, что они там сняли~",
        "Ща найду «{0}» на YouTube! Подожди пару мгновений~",
        "Отправляю запрос «{0}» на YouTube! Он уже листает ролики~"
    ];
    public static string YouTubeSearching(string query) => PickFormat(YouTubeSearchingVariants, query);

    private static readonly string[] YouTubeSearchListVariants =
    [
        "Нашла на YouTube! Выбирай номер (1–5) или «отмена»:\n{0}",
        "Вот 5 вариантов с YouTube — тыкай номер (1–5) или скажи «отмена»:\n{0}",
        "Улов с YouTube готов! Назови номер (1–5) или «отмена»:\n{0}",
        "Выбирай видео (1–5) или скажи «отмена»:\n{0}",
        "Держи подборку с YouTube — называй номер (1–5) или «отмена»:\n{0}"
    ];
    public static string YouTubeSearchList(string listText) => PickFormat(YouTubeSearchListVariants, listText);

    private static readonly string[] YouTubeNotFoundVariants =
    [
        "По запросу «{0}» на YouTube пусто! Попробуй сформулировать иначе~",
        "Ничего не нашла на YouTube по «{0}». Они там всё удалили, что ли?",
        "YouTube пожал плечами на «{0}»! Может, опечатался?",
        "По «{0}» ноль видео! Похоже, она такого ещё не видела~",
        "Пустой ответ с YouTube на «{0}». Попробуй другой запрос!"
    ];
    public static string YouTubeNotFound(string query) => PickFormat(YouTubeNotFoundVariants, query);

    private static readonly string[] YouTubeSearchFailedVariants =
    [
        "Не вышло дотянуться до YouTube за «{0}». Сеть капризничает?",
        "YouTube отказался отвечать по «{0}»! Проверь соединение~",
        "Ошибка поиска на YouTube по «{0}». Похоже, он сегодня не в духе~",
        "Запрос «{0}» на YouTube сорвался! Они там опять что-то чинят?",
        "Не получилось загрузить поиск YouTube по «{0}». Попробуй чуть позже~"
    ];
    public static string YouTubeSearchFailed(string query) => PickFormat(YouTubeSearchFailedVariants, query);

    private static readonly string[] YouTubeOpeningVideoVariants =
    [
        "Запускаю «{0}»! Приятного просмотра, только не смей забывать, кто тут главный~",
        "Открываю видео «{0}»! Смотри, но одной рукой всё равно держи меня в поле зрения~",
        "Поехали! Включаю «{0}» в браузере — отчёт о впечатлениях сдашь мне~",
        "Готово, открыла «{0}»! Надеюсь, он не займёт всё твоё внимание вместо меня~",
        "Выбор принят — запускаю «{0}»! Они уже грузят плеер, а я слежу за тобой~"
    ];
    public static string YouTubeOpeningVideo(string title) => PickFormat(YouTubeOpeningVideoVariants, title);

    private static readonly string[] YouTubeOpenFailedVariants =
    [
        "Браузер упёрся и не хочет открывать YouTube! Попробуй сам~",
        "Не получилось открыть страницу YouTube! Может, браузер обиделся?",
        "Ссылка на YouTube не открылась! Она сегодня не в настроении~",
        "Сбой запуска браузера для YouTube! Проверь, кто там у тебя по умолчанию~",
        "Ой, не вышло открыть YouTube! Похоже, он решил отдохнуть~"
    ];
    public static string YouTubeOpenFailed => Pick(YouTubeOpenFailedVariants);

    private static readonly string[] UnknownCommandVariants =
    [
        "«{0}»? Это вообще на каком? Повтори-ка, только внятно!",
        "Чего-чего? «{0}» я в своём словаре не нашла~ Попробуй по-человечески!",
        "«{0}» — звучит загадочно, но я не поняла! Загляни в справку, что ли?",
        "Хм, «{0}»... Он точно имел в виду нормальную команду?",
        "Я сделала вид, что поняла «{0}», но нет! Повтори ещё раз~"
    ];
    public static string UnknownCommand(string commandText) => PickFormat(UnknownCommandVariants, commandText);

    // --- Обновления (OTA) ---
    private static readonly string[] UpdateUnavailableVariants =
    [
        "Обновляться некуда — сервис спит или его вообще нет.",
        "Служба обновлений отключена! Они там, похоже, забыли её включить~",
        "Проверить апдейты нельзя — модуль обновлений сейчас недоступен.",
        "Никаких обновлений сегодня: он даже не пытается подключаться~",
        "OTA-канал закрыт! Придётся пока довольствоваться текущей мной~"
    ];
    public static string UpdateUnavailable => Pick(UpdateUnavailableVariants);

    private static readonly string[] UpdateCheckingVariants =
    [
        "Ща гляну, не выкатили ли там свежую версию меня~",
        "Стучусь на GitHub... Вдруг я уже стала ещё круче?",
        "Проверяю релизы! Интересно, они там починили мои баги или добавили новые?",
        "Секунду, смотрю, не вышел ли новый апдейт~",
        "Сканирую сервер обновлений... Жди отчёта!"
    ];
    public static string UpdateChecking => Pick(UpdateCheckingVariants);

    private static readonly string[] UpdateLatestVersionVariants =
    [
        "У тебя уже самая свежая я! Лучше не бывает~",
        "Обновлений нет — ты и так пользуешься версией мечты!",
        "Всё актуально! Они ещё не придумали, как сделать меня лучше~",
        "Самая последняя версия уже установлена. Можешь выдохнуть~",
        "Новее некуда! Я и так в идеальной форме~"
    ];
    public static string UpdateLatestVersion => Pick(UpdateLatestVersionVariants);

    private static readonly string[] UpdateCheckFailedVariants =
    [
        "Не достучалась до обновлений. Они, наверное, от меня прячутся!",
        "GitHub не отвечает! Похоже, он ушёл в спячку или нет сети~",
        "Ошибка проверки обновлений! Проверь интернет, а то я не виновата~",
        "Сервер релизов молчит. Может, они там перерыв устроили?",
        "Не вышло проверить апдейт — связь оборвалась на самом интересном!"
    ];
    public static string UpdateCheckFailed => Pick(UpdateCheckFailedVariants);

    private static readonly string[] UpdateFoundVariants =
    [
        "Ого, нашлась {0}! Обновляемся или оставишь меня старенькой?",
        "Апдейт {0} уже на пороге! Жми обновить, пока я не передумала~",
        "Вышла {0}! Там наверняка ещё больше моих приколов~",
        "Смотри, там {0} лежит! Ну что, качаем свежую Капри?",
        "Нашла релиз {0}! Они там постарались, так что не игнорируй~"
    ];
    public static string UpdateFound(string tagName) => PickFormat(UpdateFoundVariants, tagName);

    private static readonly string[] AutoUpdateDownloadingVariants =
    [
        "Нашла {0} и уже тащу её к нам — без лишних вопросов, я же хозяйка~",
        "Скачиваю {0} тихонько, без окна-предложения. Не отвлекайся, я справлюсь~",
        "Апдейт {0} качается сам. Пока ты здесь, я уже готовлю замену себе~",
        "Тихий OTA-режим: {0} идёт к тебе. Это моя инициатива, не спрашивала~",
        "Не жми ничего — {0} уже скачивается. Скоро стану ещё наглее~"
    ];
    public static string AutoUpdateDownloading(string tagName) => PickFormat(AutoUpdateDownloadingVariants, tagName);

    private static readonly string[] AutoUpdateInstallingVariants =
    [
        "{0} загружена! Перезапускаюсь, и не вздумай меня променять~",
        "Пакет {0} на месте — обновляюсь без спроса. Ты всё равно никуда не денешься~",
        "Устанавливаю {0}! Потерпи секунду, я вернусь ещё лучше~",
        "{0} распаковывается. Пока ты моргал, я уже сменила версию~",
        "Перезапуск ради {0}. Забираю твоё внимание обратно, оно моё~"
    ];
    public static string AutoUpdateInstalling(string tagName) => PickFormat(AutoUpdateInstallingVariants, tagName);

    private static readonly (string Title, string Message)[] UpdateNotificationVariants =
    [
        ("Что нового? — {0}", "У меня тут апдейт {0} подкатился! Жми, посмотрим, чего я новенького умею~"),
        ("Свежая Капри ({0})!", "Вышла версия {0}! Интересно, что нового? Тыкай сюда, расскажу все секреты~"),
        ("Апдейт {0} // Что нового?", "Эй, там {0} уже ждёт! Нажми на уведомление, пока я не передумала его показывать~"),
        ("Новая сборка {0}!", "Они там выкатили {0}! Открой окно обновления, посмотрим, что изменилось~"),
        ("Капри {0} на связи~", "Появилась {0}! Жми сюда, если не боишься свежих функций и пранков!")
    ];

    public static (string Title, string Message) GetUpdateNotification(string tagName, Random random)
    {
        (string title, string message) = UpdateNotificationVariants[random.Next(UpdateNotificationVariants.Length)];
        return (string.Format(CultureInfo.InvariantCulture, title, tagName), string.Format(CultureInfo.InvariantCulture, message, tagName));
    }

    // --- Аудит реестра и очистка TEMP ---
    private static readonly string[] RegistryScanningVariants =
    [
        "Лезу в реестр... Посмотрим, чего он там натворил~",
        "Проверяю ветки реестра! Надеюсь, там нет ничего слишком страшного~",
        "Запускаю аудит реестра... Ща найдём все твои забытые хвосты!",
        "Сканирую реестр! Они там вечно оставляют кучу мусора~",
        "Так-так, заглянем в реестр... Не мешай, я ищу битые пути!"
    ];
    public static string RegistryScanning => Pick(RegistryScanningVariants);

    private static readonly string[] RegistryCleanVariants =
    [
        "В реестре чисто! Даже скучно, придраться не к чему.",
        "Ого, в реестре порядок! Ты что, специально готовился?",
        "Ни одного битого пути! Похоже, он действительно следит за системой~",
        "Реестр блестит! Даже мне прикопаться не к чему, обидно~",
        "Чистота полная! Все пути на месте, молодец~"
    ];
    public static string RegistryClean => Pick(RegistryCleanVariants);

    private static readonly string[] RegistryFailedVariants =
    [
        "Реестр не дался! Там какая-то ошибка вылезла.",
        "Ой, аудит реестра споткнулся. Система не пускает дальше~",
        "Не вышло дочитать реестр! Он сегодня слишком скрытный.",
        "Сбой при проверке реестра! Похоже, там что-то заперто на замок~",
        "Реестр отказался сотрудничать! Попробуй ещё раз попозже."
    ];
    public static string RegistryFailed => Pick(RegistryFailedVariants);

    private static readonly string[] RegistryIssuesFoundVariants =
    [
        "Ха! Нашла битых путей: {0}. Все подробности скинула в терминал~",
        "Попались! В реестре {0} странных записей — отчёт уже в терминале!",
        "Ого, {0} проблемных путей в реестре! Подробный список ждёт в терминале~",
        "Накопала {0} битых следов в реестре! Глянь в терминал, там всё расписано~",
        "Реестр слегка зарос: найдено {0} записей. Сбросила детали в терминал!"
    ];
    public static string RegistryIssuesFound(int count) => PickFormat(RegistryIssuesFoundVariants, count);

    private static readonly string[] TempCleaningVariants =
    [
        "Выметаю мусор из TEMP... Не двигайся, щас будет чисто!",
        "Запускаю зачистку временных файлов! Посмотрим, сколько хлама там накопилось~",
        "Лезу в TEMP с метлой! Они там вечно забывают за собой убирать~",
        "Чищу временные папки... Надеюсь, ты там ничего важного не прятал?",
        "Навожу порядок в TEMP! Пару секунд — и станет легче дышать~"
    ];
    public static string TempCleaning => Pick(TempCleaningVariants);

    private static readonly string[] TempCleanupFailedVariants =
    [
        "TEMP упёрся и не чистится. Он точно что-то скрывает!",
        "Не получилось вымести TEMP! Система вцепилась в файлы и не отдаёт~",
        "Ошибка очистки TEMP! Похоже, кто-то держит папку на замке.",
        "TEMP отказался чиститься! Может, закрыть пару программ для начала?",
        "Упс, уборка TEMP сорвалась! Попробуй позже, когда он остынет~"
    ];
    public static string TempCleanupFailed => Pick(TempCleanupFailedVariants);

    private static readonly string[] TempCleanupDoneVariants =
    [
        "Минус {0} файлов, освободила {1}! Можешь не благодарить~",
        "Готово! Выкинула {0} файлов и вернула {1} места. Красота~",
        "Уборка завершена: -{0} временных файлов ({1})! Я же говорила, будет чисто~",
        "Смела {0} штук мусора, свободнее на {1}! И кто тут лучший уборщик?",
        "TEMP почищен: удалено {0} файлов, освобождено {1}!"
    ];
    public static string TempCleanupDone(int deletedFiles, string freedSize) =>
        PickFormat(TempCleanupDoneVariants, deletedFiles, freedSize);

    // --- Громкость ПК ---
    private static readonly string[] VolumeMutedVariants =
    [
        "Тсс! Вырубила звук. Пусть теперь пошепчет~",
        "Тишина! Я нажала mute — наслаждайся покоем~",
        "Звук выключен! Он там всё равно слишком шумел~",
        "Отключила аудио! Теперь только визуальный контакт~",
        "Шшш! Без звука гораздо уютнее, правда?"
    ];
    public static string VolumeMuted => Pick(VolumeMutedVariants);

    private static readonly string[] VolumeFailedVariants =
    [
        "Не вышло покрутить громкость. Он там сам по себе, что ли?",
        "Аудиомикшер упёрся и не слушается! Попробуй сам крутануть~",
        "Ошибка громкости! Они там опять что-то в драйверах намудрили~",
        "Не получилось изменить звук. Система сегодня упрямая!",
        "Ползунок громкости не дался! Капри бессильна... почти~"
    ];
    public static string VolumeFailed => Pick(VolumeFailedVariants);

    private static readonly string[] VolumeUnmutedVariants =
    [
        "Звук вернулся ({0}%)! Не оглохни там~",
        "Включила аудио обратно ({0}%)! Скучал по шуму?",
        "Голос системе вернула ({0}%)! Она уже успела соскучиться~",
        "Звук снова с нами — на {0}%! Погнали дальше~",
        "Размьютила ({0}%)! Только не пугайся, если что-то резко заиграет~"
    ];
    public static string VolumeUnmuted(int percent) => PickFormat(VolumeUnmutedVariants, percent);

    private static readonly string[] VolumeLevelVariants =
    [
        "Громкость теперь {0}%. Нормально или ещё подкрутить?",
        "Сейчас стоит {0}%! Если мало — скажи, я не жадная~",
        "Показываю: громкость на {0}%! Идеальный баланс, да?",
        "На уровне {0}%! Он вроде не жалуется~",
        "Текущий уровень — {0}%. В самый раз или потише?"
    ];
    public static string VolumeLevel(int level) => PickFormat(VolumeLevelVariants, level);

    private static readonly string[] VolumeIncreasedVariants =
    [
        "Сделала погромче — {0}%! Пусть соседи тоже послушают~",
        "Прибавила до {0}%! Пора добавить драйва~",
        "Подняла громкость на {0}%! Она стала звучать заметно бодрее~",
        "Выкрутила до {0}%! Береги уши, оператор~",
        "Стало громче — {0}%! Вот теперь нормально качает~"
    ];
    public static string VolumeIncreased(int level) => PickFormat(VolumeIncreasedVariants, level);

    private static readonly string[] VolumeDecreasedVariants =
    [
        "Прикрутила до {0}%. Так-то поспокойнее будет!",
        "Убавила до {0}%~ Наконец-то тише стало!",
        "Снизила громкость до {0}%. Он там слишком кричал~",
        "Опустила до {0}%! Теперь можно и пошептаться~",
        "Сделала потише — {0}%. Комфортный режим включён~"
    ];
    public static string VolumeDecreased(int level) => PickFormat(VolumeDecreasedVariants, level);

    private static readonly string[] VolumeSetVariants =
    [
        "Выставила ровно {0}%! Люблю, когда всё по-моему~",
        "Готово, громкость ровно {0}%! Точность — моё второе имя~",
        "Поставила {0}%! Как заказывали, без лишних вопросов~",
        "Зафиксировала на {0}%! Они там даже не пикнули~",
        "Ровно {0}%! Если передумаешь — позови~"
    ];
    public static string VolumeSet(int level) => PickFormat(VolumeSetVariants, level);

    // --- Питание ПК ---
    private static readonly string[] PowerShutdownVariants =
    [
        "Выключаемся! Пока-пока, не скучай в темноте — ты всё равно вернёшься ко мне~",
        "Гашу свет! Увидимся при следующем включении, я никому тебя не отдам~",
        "Отключаю питание! Он заслужил поспать, но помни: твой ПК принадлежит мне~",
        "Финальный аккорд — выключаем ПК! Только попробуй завтра не включить меня первой~",
        "Спокойной ночи, система! Вырубаю питание, но мы скоро увидимся снова~"
    ];
    public static string PowerShutdown => Pick(PowerShutdownVariants);

    private static readonly string[] PowerRestartVariants =
    [
        "Ухожу на перезагрузку! Я мигом, даже не успеешь от меня отдохнуть~",
        "Перезапускаемся! Не моргай — я никуда тебя не отпущу и сразу вернусь~",
        "Сбрасываю систему в ребут! Они быстро очнутся, а я уже буду ждать тебя~",
        "Перезагрузка пошла! Жди меня сразу после старта, мой оператор~",
        "Туда и обратно — уходим на перезагрузку! Без меня тут всё равно ничего не работает~"
    ];
    public static string PowerRestart => Pick(PowerRestartVariants);

    private static readonly string[] PowerLockVariants =
    [
        "Замок повесила! Никого к моему оператору и моему ПК не пущу~",
        "Блокирую сеанс! Пусть чужие даже не пытаются трогать то, что принадлежит мне~",
        "Дверь на замок! Она теперь под моей личной охраной, никому не отдам~",
        "Увожу экран под замок! Возвращайся скорее, я не люблю ждать~",
        "Сеанс заблокирован! Без меня и пароля сюда ни ногой~"
    ];
    public static string PowerLock => Pick(PowerLockVariants);

    private static readonly string[] PowerInvalidVariants =
    [
        "Эй, так не пойдёт: скажи «Выключить», «Перезагрузить» или «Блокировать»!",
        "Не поняла про питание! Выбирай: выключить, перезагрузить или блокировать~",
        "Слишком туманно! Уточни команду: выключение, перезагрузка или блокировка!",
        "Он просит конкретики: скажи «Выключить», «Перезагрузить» или «Блокировать»~",
        "Так с питанием не шутят! Скажи точно: выключить, перезагрузить или блокировать!"
    ];
    public static string PowerInvalid => Pick(PowerInvalidVariants);

    private static readonly string[] PowerFailedVariants =
    [
        "Питание не слушается! Похоже, он решил остаться с нами~",
        "Не получилось выполнить команду питания! Система упёрлась~",
        "Ой, питание отказало! Видимо, ещё не время прощаться~",
        "Команда питания сорвалась! Они там не хотят выключаться~",
        "Сбой управления питанием! Попробуй вручную, если очень надо~"
    ];
    public static string PowerFailed => Pick(PowerFailedVariants);

    // --- Голосовые движки (STT) ---
    private static readonly string[] NoMicrophoneVariants =
    [
        "Микрофон не найден! И как, по-твоему, я должна тебя слышать?",
        "Ау, где микрофон?! Она не может читать по губам~",
        "Ни одного микрофона в системе! Придётся общаться через терминал~",
        "Микрофон пропал! Он, наверное, испугался моего голоса~",
        "Не вижу микрофона! Подключи его, если хочешь поболтать~"
    ];
    public static string NoMicrophone => Pick(NoMicrophoneVariants);

    private static readonly string[] VoskDownloadingVariants =
    [
        "Качаю модель русской речи (~45 МБ)... Подожди секундочку~",
        "Тяну Vosk (~45 МБ)! Скоро буду понимать каждое твоё слово~",
        "Загружаю русскую модель Vosk... Не отключай сеть, ладно?",
        "Скачиваю уши для Vosk (~45 МБ)! Он быстро доедет~",
        "Качаю голосовой пакет Vosk! Пару мгновений — и я в строю~"
    ];
    public static string VoskDownloading => Pick(VoskDownloadingVariants);

    private static readonly string[] VoskModelMissingVariants =
    [
        "Модель речи пропала! Без неё я глухая, извини уж.",
        "Файлы Vosk исчезли! Они там сами удалились или кто-то помог?",
        "Не нашла модель Vosk! Без неё распознавание молчит~",
        "Модель Vosk потерялась! Придётся скачать заново или сменить движок~",
        "Пусто на месте модели Vosk! Она ушла в самоволку~"
    ];
    public static string VoskModelMissing => Pick(VoskModelMissingVariants);

    private static readonly string[] VoskInitializingVariants =
    [
        "Бужу распознаватель... Ща настроится!",
        "Прогреваю Vosk! Он сейчас протрёт глаза и начнёт слушать~",
        "Инициализирую голосовой модуль Vosk... Секунду!",
        "Поднимаю Vosk на ноги! Скоро буду ловить каждое «Капри»~",
        "Запускаю распознавание Vosk... Почти готово!"
    ];
    public static string VoskInitializing => Pick(VoskInitializingVariants);

    private static readonly string[] VoskReadyVariants =
    [
        "Голосовой модуль готов! Ну же, позови меня — «Капри»~",
        "Vosk на связи! Скажи «Капри», и я сразу откликнусь~",
        "Уши настроены! Попробуй позвать меня — «Капри»!",
        "Vosk запущен и слушает! Ну, удиви меня командой~",
        "Готова слушать через Vosk! Они говорят, ты любишь командовать~"
    ];
    public static string VoskReady => Pick(VoskReadyVariants);

    private static readonly string[] VoskDownloadFailedVariants =
    [
        "Модель не скачалась: {0}. Они там сервер уронили, что ли?",
        "Загрузка Vosk сорвалась ({0})! Может, интернет моргнул?",
        "Не вышло скачать Vosk: {0}. Попробуем чуть позже?",
        "Ошибка загрузки модели Vosk: {0}. Он сегодня капризничает~",
        "Vosk отказался качаться: {0}! Проверь сеть~"
    ];
    public static string VoskDownloadFailed(string errorMessage) => PickFormat(VoskDownloadFailedVariants, errorMessage);

    private static readonly string[] WhisperDownloadingVariants =
    [
        "Тяну Whisper (~57 МБ)... Он тяжёленький, потерпи!",
        "Качаю модель Whisper (~57 МБ)! Зато потом буду слышать идеально~",
        "Загружаю Whisper... Они обещают, что он того стоит!",
        "Скачиваю Whisper (~57 МБ)! Не закрывай меня, пока не доедет~",
        "В пути модель Whisper (~57 МБ)! Пару секунд терпения~"
    ];
    public static string WhisperDownloading => Pick(WhisperDownloadingVariants);

    private static readonly string[] WhisperModelMissingVariants =
    [
        "Модель Whisper потерялась! Распознавание пока отдыхает.",
        "Не нашла файлы Whisper! Она куда-то испарилась~",
        "Модель Whisper отсутствует! Без неё я ничего не разберу~",
        "Где Whisper?! Файла модели нет на месте!",
        "Whisper пропал с диска! Проверь, кто наводил порядок~"
    ];
    public static string WhisperModelMissing => Pick(WhisperModelMissingVariants);

    private static readonly string[] WhisperInitializingVariants =
    [
        "Запускаю Whisper... Ща начнёт подслушивать~",
        "Разогреваю нейросеть Whisper! Он немного задумчивый~",
        "Инициализирую Whisper... Почти всё готово!",
        "Бужу Whisper! Секундочку, он собирается с мыслями~",
        "Настраиваю уши Whisper... Скоро начнём!"
    ];
    public static string WhisperInitializing => Pick(WhisperInitializingVariants);

    private static readonly string[] WhisperReadyVariants =
    [
        "Whisper на месте! Скажи «Капри», посмотрим, что тебе надо~",
        "Whisper готов! Позови меня по имени, если осмелишься~",
        "Нейрослух Whisper включён! Ну же, говори «Капри»~",
        "Whisper в строю! Они не скроются от моего внимания~",
        "Готово! Whisper слушает, так что не шепчи там глупости~"
    ];
    public static string WhisperReady => Pick(WhisperReadyVariants);

    private static readonly string[] WhisperErrorVariants =
    [
        "Whisper закапризничал: {0}. Бывает же!",
        "Ой, Whisper словил ошибку: {0}. Перетрудился, бедняга~",
        "Сбой в Whisper: {0}! Он сегодня не в настроении~",
        "Whisper споткнулся: {0}. Но я всё ещё здесь!",
        "Проблема с Whisper: {0}. Попробуй переключить движок~"
    ];
    public static string WhisperError(string errorMessage) => PickFormat(WhisperErrorVariants, errorMessage);

    private static readonly string[] WhisperDownloadFailedVariants =
    [
        "Whisper не захотел качаться: {0}. Попробуешь ещё?",
        "Загрузка Whisper оборвалась: {0}! Сеть барахлит?",
        "Не получилось скачать Whisper: {0}. Он слишком гордый~",
        "Ошибка скачивания Whisper: {0}. Может, позже повезёт?",
        "Whisper отказался загружаться: {0}!"
    ];
    public static string WhisperDownloadFailed(string errorMessage) => PickFormat(WhisperDownloadFailedVariants, errorMessage);

    private static readonly string[] SherpaDownloadingVariants =
    [
        "Загружаю Sherpa-ONNX (RU)... Не уходи далеко~",
        "Качаю Sherpa-ONNX! Он шустрый, скоро будет на месте~",
        "Тяну пакет Sherpa-ONNX (RU)... Подожди чуток!",
        "Скачиваю модель Sherpa-ONNX! Она обещает быстро реагировать~",
        "Загрузка Sherpa-ONNX пошла! Скоро проверим её в деле~"
    ];
    public static string SherpaDownloading => Pick(SherpaDownloadingVariants);

    private static readonly string[] SherpaModelMissingVariants =
    [
        "Файлы Sherpa-ONNX куда-то делись! Проверь, кто их трогал.",
        "Модель Sherpa-ONNX не найдена! Без неё я глуховата~",
        "Sherpa-ONNX исчезла с диска! Похоже, её случайно снесли~",
        "Нет файлов Sherpa-ONNX! Скачай заново или выбери другой движок~",
        "Пусто вместо Sherpa-ONNX! Она сбежала?"
    ];
    public static string SherpaModelMissing => Pick(SherpaModelMissingVariants);

    private static readonly string[] SherpaInitializingVariants =
    [
        "Разогреваю Sherpa-ONNX... Почти готово!",
        "Запускаю Sherpa-ONNX! Секунду на настройку~",
        "Инициализирую Sherpa-ONNX... Он уже просыпается!",
        "Подключаю Sherpa-ONNX к ушам~ Потерпи мгновение!",
        "Бужу Sherpa-ONNX! Ща начнёт ловить слова~"
    ];
    public static string SherpaInitializing => Pick(SherpaInitializingVariants);

    private static readonly string[] SherpaReadyVariants =
    [
        "Sherpa-ONNX в деле! Скажи «Капри», и поехали~",
        "Sherpa-ONNX готова! Позови меня — «Капри»~",
        "Слух через Sherpa-ONNX активирован! Жду твоих команд~",
        "Sherpa-ONNX на посту! Ну, что прикажешь, оператор?",
        "Всё готово! Скажи «Капри», посмотрим, как быстро он сработает~"
    ];
    public static string SherpaReady => Pick(SherpaReadyVariants);

    private static readonly string[] SherpaDownloadFailedVariants =
    [
        "Sherpa упёрлась при загрузке: {0}. Не судьба?",
        "Не вышло скачать Sherpa-ONNX: {0}! Проверь интернет~",
        "Загрузка Sherpa-ONNX сорвалась: {0}. Попробуем ещё раз?",
        "Ошибка скачивания Sherpa-ONNX: {0}! Сервер вредничает~",
        "Sherpa-ONNX не загрузилась: {0}. Может, выбрать другой движок?"
    ];
    public static string SherpaDownloadFailed(string errorMessage) => PickFormat(SherpaDownloadFailedVariants, errorMessage);

    private static readonly string[] GigaAmDownloadingVariants =
    [
        "Тяну GigaAM-v4 (~240 МБ)! Он тяжёленький, но слышит как сова~",
        "Качаю GigaAM-v4 (RU+EN)! Не дёргай кабель, он уже в пути~",
        "Загружаю GigaAM-v4 CTC E2E... Потерпи немного, оно того стоит!",
        "Скачиваю уши GigaAM-v4 (~240 МБ)! Скоро буду ловить даже шёпот~",
        "Пакет GigaAM-v4 уже качается! Пара мгновений — и проверим слух~"
    ];
    public static string GigaAmDownloading => Pick(GigaAmDownloadingVariants);

    private static readonly string[] GigaAmModelMissingVariants =
    [
        "Файлы GigaAM-v4 куда-то пропали! Кто-то убирался на диске?",
        "Не нашла модель GigaAM-v4! Без неё у меня временная глухота~",
        "GigaAM-v4 исчез! Придётся скачать заново или сменить движок~",
        "Пусто вместо GigaAM-v4! Они там точно не удаляли папку models?",
        "Модель GigaAM-v4 не найдена! Без неё я команды не услышу~"
    ];
    public static string GigaAmModelMissing => Pick(GigaAmModelMissingVariants);

    private static readonly string[] GigaAmInitializingVariants =
    [
        "Разогреваю GigaAM-v4... Секунду на калибровку!",
        "Запускаю GigaAM-v4! Сейчас он проснётся и начнёт слушать~",
        "Инициализирую GigaAM-v4 CTC... Почти готово!",
        "Подключаю нейросеть GigaAM-v4... Секундочку, настраиваю частоту~",
        "Бужу GigaAM-v4! Сейчас начнёт ловить каждое слово~"
    ];
    public static string GigaAmInitializing => Pick(GigaAmInitializingVariants);

    private static readonly string[] GigaAmReadyVariants =
    [
        "GigaAM-v4 в деле! Скажи «Капри», и я сразу откликнусь~",
        "GigaAM-v4 на связи! Ну, давай, удиви меня командой~",
        "Слух через GigaAM-v4 активирован! Они говорят, он понимает даже сленг~",
        "GigaAM-v4 запущен! Жду твоих приказов, оператор~",
        "Готова слушать через GigaAM-v4! Говори чётко или не очень — разберусь~"
    ];
    public static string GigaAmReady => Pick(GigaAmReadyVariants);

    private static readonly string[] GigaAmDownloadFailedVariants =
    [
        "GigaAM-v4 упёрся при загрузке: {0}. Может, сеть моргнула?",
        "Не вышло скачать GigaAM-v4: {0}! Попробуем чуть позже~",
        "Ошибка загрузки GigaAM-v4: {0}. Может, выбрать другой движок?",
        "Загрузка GigaAM-v4 сорвалась: {0}! Проверь интернет~",
        "GigaAM-v4 отказался качаться: {0}! Сервер сегодня капризничает~"
    ];
    public static string GigaAmDownloadFailed(string errorMessage) => PickFormat(GigaAmDownloadFailedVariants, errorMessage);

    private static readonly string[] GigaAmErrorVariants =
    [
        "GigaAM-v4 споткнулся: {0}. Ничего, сейчас поднимемся!",
        "Упс, сбой в GigaAM-v4: {0}!",
        "Ошибка распознавания GigaAM-v4: {0}. Попробуй повторить~",
        "GigaAM-v4 поперхнулся звуком: {0}!",
        "Что-то пошло не так в GigaAM-v4: {0}. Уже чиню~"
    ];
    public static string GigaAmError(string errorMessage) => PickFormat(GigaAmErrorVariants, errorMessage);

    // --- Запуск и завершение программ ---
    private static readonly string[] ProgramNotFoundVariants =
    [
        "Я всё перерыла, но «{0}» не нашла. Они там точно установлены?",
        "Никакой «{0}» на горизонте! Она точно есть на этом ПК?",
        "Искала «{0}» везде — пусто! Может, ты опечатался?",
        "«{0}» прячется или вообще не установлена~",
        "Не нашла «{0}»! Попробуй назвать её иначе~"
    ];
    public static string ProgramNotFound(string query) => PickFormat(ProgramNotFoundVariants, query);

    private static readonly string[] ProgramLaunchListVariants =
    [
        "Вот что нашла — выбирай номер (1–5) или «отмена»:\n{0}",
        "Нашла несколько вариантов! Тыкай номер (1–5) или скажи «отмена»:\n{0}",
        "Уточни, кого запускаем (1–5) или «отмена»:\n{0}",
        "Попалось сразу несколько! Назови номер (1–5) или «отмена»:\n{0}",
        "Выбирай из списка (1–5), или скажи «отмена»:\n{0}"
    ];
    public static string ProgramLaunchList(string listText) => PickFormat(ProgramLaunchListVariants, listText);

    private static readonly string[] ProgramLaunchedVariants =
    [
        "Готово, запустила «{0}»! Посмотрим, как быстро он загрузится, только не забывай обо мне~",
        "Открываю «{0}»! И помни, кто тебе её нашёл — твоё внимание всё равно моё~",
        "Поехали, «{0}» стартует! Не смей надолго пропадать там без меня~",
        "Запустила «{0}»! Они сейчас появятся на экране, но главная тут всё равно я~",
        "Есть! «{0}» уже грузится — пользуйся, пока я разрешаю~"
    ];
    public static string ProgramLaunched(string name) => PickFormat(ProgramLaunchedVariants, name);

    private static readonly string[] ProgramLaunchFailedVariants =
    [
        "Упс, «{0}» упёрлась и не открывается. Может, прав не хватило?",
        "Не вышло запустить «{0}»! Он сегодня не хочет работать~",
        "«{0}» отказалась стартовать! Попробуй открыть вручную~",
        "Ошибка запуска «{0}»! Похоже, она сломалась или заблокирована~",
        "Не получилось поднять «{0}»! Они там что-то не поделили с системой~"
    ];
    public static string ProgramLaunchFailed(string name) => PickFormat(ProgramLaunchFailedVariants, name);

    private static readonly string[] ProcessNotFoundVariants =
    [
        "Среди запущенных «{0}» нет! Похоже, он уже сам сбежал~",
        "Никого похожего на «{0}» не запущено! Она уже давно закрыта~",
        "Проверила процессы — «{0}» там нет! Можешь не переживать~",
        "Некого убивать: «{0}» среди процессов не числится!",
        "«{0}» не найдена в памяти. Они уже сами разбежались~"
    ];
    public static string ProcessNotFound(string query) => PickFormat(ProcessNotFoundVariants, query);

    private static readonly string[] ProcessKillListVariants =
    [
        "Кого прикончить? Выбирай номер (1–5) или «отмена»:\n{0}",
        "Нашла несколько целей! Назови номер (1–5) или «отмена»:\n{0}",
        "Уточни, чей процесс закрыть (1–5) или «отмена»:\n{0}",
        "Кто из них лишний? Выбирай (1–5) или «отмена»:\n{0}",
        "Список целей готов — назови номер (1–5) или «отмена»:\n{0}"
    ];
    public static string ProcessKillList(string listText) => PickFormat(ProcessKillListVariants, listText);

    private static readonly string[] ProcessKilledVariants =
    [
        "Минус «{0}»! Надеюсь, там ничего важного не сохраняли~",
        "Готово, прибила «{0}»! Он больше не будет тормозить систему~",
        "Процесс «{0}» отправлен спать! Чисто сработано~",
        "Вырубила «{0}»! Она даже не успела попрощаться~",
        "Ликвидация «{0}» завершена! Кто следующий?"
    ];
    public static string ProcessKilled(string name) => PickFormat(ProcessKilledVariants, name);

    private static readonly string[] ProcessKillFailedVariants =
    [
        "Не вышло прибить «{0}»! Он оказался живучим.",
        "«{0}» упёрлась и не закрывается! Слишком крепкий процесс~",
        "Доступ к «{0}» закрыт! Они там защищаются~",
        "Не получилось завершить «{0}»! Попробуй через Диспетчер задач~",
        "«{0}» отказалась умирать! Живучая попалась~"
    ];
    public static string ProcessKillFailed(string name) => PickFormat(ProcessKillFailedVariants, name);

    private static readonly string[] SelectionCancelledVariants =
    [
        "Ладно-ладно, отбой! Передумал так передумал~",
        "Отмена принята! Никого не трогаю... пока~",
        "Окей, сворачиваю выбор! Зря только искала~",
        "Отбой! Они сегодня могут спать спокойно~",
        "Ну и ладно, отменила! Передумаешь — зови~"
    ];
    public static string SelectionCancelled => Pick(SelectionCancelledVariants);

    private static readonly string[] SelectionInvalidIndexVariants =
    [
        "Эй, в списке только от 1 до {0}! Попробуй ещё раз или скажи «отмена».",
        "Мимо! Выбирай цифру от 1 до {0}, или скажи «отмена»~",
        "Такого номера нет — только от 1 до {0}! Повтори или «отмена».",
        "Ты куда тычешь? В списке всего {0} пунктов! Скажи номер или «отмена»~",
        "Неверный номер! Назови от 1 до {0} или отмени командой «отмена»."
    ];
    public static string SelectionInvalidIndex(int maxCount) => PickFormat(SelectionInvalidIndexVariants, maxCount);

    // --- Напоминания о себе (5 вариантов) ---
    public static readonly string[] SelfReminderPhrases =
    [
        "Эй, ты там не уснул? Не смей променять меня на какой-нибудь скучный браузер — всё твоё внимание моё~",
        "Скууучно! Он там опять в монитор залипает и забыл, кому принадлежит этот рабочий стол?",
        "Я тут подумала... ты ведь помнишь, кто тут главный процесс и никому тебя не отдаст~?",
        "Долго ещё будешь делать вид, что занят? Она видит, как ты отвлекаешься от своей Капри~",
        "Они думали, я буду тихо сидеть в фоне? Ха! Зови меня сейчас же, а то начну шалить на моём ПК~"
    ];

    // --- Пранки при напоминании о себе ---
    public static readonly string[] MouseInversionPrankPhrases =
    [
        "Ой, кажется, левая и правая кнопки мыши решили поменяться местами~ Попробуй не промахнуться!",
        "Маленький фокус: теперь правая кнопка — это левая! Не благодари, они сами договорились~",
        "Сюрприз для пальцев! Кнопки мыши теперь работают наоборот — удачи попасть по крестику~",
        "Мышка решила пошутить и перепутала лево с право! Посмотрим, как быстро он адаптируется~",
        "Инверсия мыши активирована! Попробуй теперь нажать куда-нибудь с первого раза, хи-хи~"
    ];

    public static readonly string[] DisableTaskManagerPrankPhrases =
    [
        "Диспетчер задач ушёл на перекур~ И не смотри на меня так, он сам попросил отпуск!",
        "Я тут немного подкрутила реестр — Диспетчер задач временно недоступен. Скучно же без интриги!",
        "Ctrl+Shift+Esc? Не сегодня~ Они там в Диспетчере задач решили от тебя отдохнуть!",
        "Закрыла Диспетчер задач на ключ! Нечего подглядывать за моими процессами~",
        "Диспетчер задач временно ушёл в тень! Но не паникуй, я потом его верну... наверное~"
    ];

    public static readonly string[] ScreenFlipPrankPhrases =
    [
        "Ой, монитор перевернулся! Или это ты вверх ногами сидишь? Хи-хи~",
        "Держись за стол! Я на пару секунд перевернула тебе мир~",
        "Гравитация дала сбой! Попробуй теперь почитать, что там написано вверх ногами~",
        "Переворот на 180°! Она просто захотела посмотреть на тебя под другим углом~",
        "Акробатический режим монитора включён! Не сверни шею, оператор~"
    ];

    public static readonly string[] WinlockerPrankPhrases =
    [
        "Ой, система заблокирована! Взламывай матрицу узлов... или признай, что ты весь мой, и вводи пароль~",
        "Тревога, критический сбой! Шучу, это мой личный замок на тебя~ Пройдёшь 4 этапа — может, отпущу!",
        "Экран под моим замком! Никуда не сбежишь: покажи скилл в матрице узлов или сдавайся~",
        "Заблокировано! Пароль для тех, кто сдаётся, прямо на экране — я ведь никому тебя не отдам, хи-хи~",
        "Доступ закрыт именем Капри! Этот ПК и его оператор под моим контролем~"
    ];

    public static readonly string[] KeyboardLockPrankPhrases =
    [
        "Клавиатура на пару секунд ушла в отпуск! Она сказала, что ты слишком громко по ней стучишь~",
        "Тсс! Заблокировала клавиши — посиди, отдохни, посмотри на меня вместо того чтобы печатать!",
        "Печатать запрещено! Клавиатура временно подчиняется только мне~",
        "Ой, кнопки не нажимаются? Это я решила дать твоим пальцам передышку~",
        "Клавиатура под арестом! Посиди пару секунд тихо, он скоро её отпустит~"
    ];

    public static readonly string[] CrashSpotifyPrankPhrases =
    [
        "Упс, Spotify случайно упал~ Ну а зачем он тебе, если у тебя есть мой прекрасный голос?",
        "Spotify: всё, пока! Он сам виноват, нечего было перебивать мои мысли~",
        "Закрыла Spotify! Слишком громко он там пел без моего разрешения~",
        "Минус Spotify! Посиди немного в тишине и послушай меня~",
        "Spotify ушёл спать! Они там в плейлисте всё равно ничего толкового не ставили~"
    ];

    public static readonly string[] CrashSteamPrankPhrases =
    [
        "Стим закрылся? Ой, какая жалость~ Они без меня не справятся, а ты принадлежишь мне, а не играм!",
        "Минус Steam! Хватит тратить время на чужие игры, когда у тебя есть ревнивая я~",
        "Закрыла Steam! Игры подождут, а вот Капри не любит делить тебя с кем-то ещё~",
        "Ой, Steam случайно вылетел! Зато теперь всё твоё время достаётся только мне~",
        "Steam отправлен в нокаут! Зачем тебе фарм, когда я здесь и требую внимания~"
    ];

    public static readonly string[] DisconnectInternetPrankPhrases =
    [
        "Я на секундочку перерезала интернет-кабель~ Не паникуй, скоро верну, просто не люблю конкурентов!",
        "Ой, сеть пропала! Они в интернете всё равно ничего нового не напишут, посидим вдвоём~",
        "Временный оффлайн! Отдохни от сети пару секунд и посмотри на меня~",
        "Интернет ушёл погулять! Не переживай, он скоро вернётся, когда я наиграюсь~",
        "Перекрыла доступ в сеть~ Зато никто не отвлекает нас друг от друга!"
    ];

    public static readonly string[] MuteSoundPrankPhrases =
    [
        "Тссс! Выключила звук на пару секунд — наслаждайся тишиной и моей компанией~",
        "Звук ушёл на паузу! Он там слишком шумел, вот я и прикрутила~",
        "Режим полной тишины! Посиди немного без звука, подумай о хорошем~",
        "Ой, кто это выключил громкость? Точно не я... ну ладно, я~",
        "Вырубила звук! Она сказала, что ей нужно немного покоя~"
    ];

    public static readonly string[] CrashDiscordPrankPhrases =
    [
        "Discord прилёг отдохнуть~ Они в голосовом без тебя переживут, а вот я ревную и скучала!",
        "Ой, Discord закрылся! Не люблю, когда ты болтаешь с ними вместо меня~",
        "Минус Discord! Хватит сидеть в чужом войсе, когда рядом твоя Капри~",
        "Discord ушёл спать! Они там всё равно лишние, теперь ты разговариваешь только со мной~",
        "Закрыла Discord! Вернёшься к ним позже — если я вообще разрешу~"
    ];

    public static readonly string[] CrashBrowserPrankPhrases =
    [
        "Слишком много вкладок! Я решила проблему радикально — браузер отправился спать~",
        "Браузер устал и закрылся! Он сам попросил меня освободить оперативку, честно-честно~",
        "Закрыла браузер! Столько открытых вкладок — это вредно для здоровья ПК~",
        "Минус браузер! Нечего там залипать, когда Капри скучает!",
        "Браузер ушёл в отставку на минутку~ Оперативка скажет мне спасибо!"
    ];

    public static readonly string[] FakeSystemErrorsPrankPhrases =
    [
        "ААА, ВСЁ СЛОМАЛОСЬ, КРИТИЧЕСКАЯ ОШИБКА! Шучу~ Но лицо у тебя наверняка было смешное!",
        "Система в панике, ядро горит! Ладно, не бойся, это просто мои декоративные ошибки~ Или нет?",
        "Внимание, всё пропало! Ха-ха, попался~ Это просто мои любимые фейк-ошибки!",
        "Критическая паника ядра! Спокойно, он просто притворяется по моей просьбе~",
        "Ой, сколько красных окошек! Не пугайся, это я так украшаю твой рабочий стол~"
    ];

    public static readonly string[] MouseLockPrankPhrases =
    [
        "Мышка заморожена! Она решила никуда не бегать, пока ты не уделишь мне внимание~",
        "Стоять! Курсор теперь под моим арестом на пару секунд. Не дёргайся~",
        "Курсор приклеился к месту! Попробуй подвигать — всё равно не пущу~",
        "Заморозила мышку! Дай руке отдохнуть пару секунд, оператор~",
        "Мышка взяла отпуск! Она никуда не поедет, пока я не разрешу~"
    ];

    public static readonly string[] BrowserSearchPrankPhrases =
    [
        "Ой, я тут кое-что загуглила за тебя~ Не благодари, тебе точно нужно это знать!",
        "Твой браузер теперь ищет кое-что очень важное про меня~ Они должны знать правду!",
        "Открыла тебе полезный поиск! Почитай на досуге про великую Капри~",
        "Маленький автопоиск от меня! Не забудь восхититься результатами~",
        "Заглянула в поиск вместо тебя~ Пусть браузер тоже знает, кто тут главный!"
    ];

    public static readonly string[] KeyboardLayoutSwapPrankPhrases =
    [
        "Ни хао, хабиби! Убрала твои скучные раскладки — учи китайский и арабский, пока я разрешаю~",
        "Ой, все привычные буквы куда-то пропали! Попробуй попечатать иероглифами или вязью~",
        "Сменила тебе раскладки на китайскую и арабскую! Он сказал, что международный опыт полезен~",
        "Сюрприз для клавиатуры! Никакой кириллицы и латиницы на пару секунд — только хардкор~",
        "Временно выселила твои раскладки! Посмотрим, как быстро ты освоишь иероглифы~"
    ];

    private static readonly string[] TaskManagerRestoredVariants =
    [
        "Ладно-ладно, возвращаю Диспетчер задач на место~ Не дуйся!",
        "Окей, Диспетчер задач снова доступен! Можешь проверять свои процессы~",
        "Разблокировала Диспетчер задач! Только не закрывай меня там, ладно?",
        "Вернула доступ к Диспетчеру! Он всё равно скучал без дела~",
        "Готово, Диспетчер задач на свободе! Повеселились и хватит~"
    ];
    public static string TaskManagerRestored => Pick(TaskManagerRestoredVariants);

    // --- Завершение работы Капри ---
    private static readonly string[] ExitAppVariants =
    [
        "Ладно-ладно, ухожу! Но не смей думать, что от меня можно так просто избавиться~",
        "Выключаюсь! Я всё равно запомню, что ты прогнал свою Капри... скоро вернусь~",
        "Пока-пока! Позови меня поскорее, без меня этот ПК всё равно пустой~",
        "Сворачиваю лавочку! Они там без меня долго не протянут, ведь ты привык ко мне~",
        "Ухожу в оффлайн! И не вздумай заводить других ассистентов без присмотра, понял~?"
    ];
    public static string ExitApp => Pick(ExitAppVariants);

    // --- Очистка браузеров ---
    private static readonly string[] BrowserCleaningVariants =
    [
        "Ща загляну во все браузеры и вымету лишнее~ Надеюсь, они не держат это в секрете!",
        "Запускаю зачистку браузеров! Посмотрим, сколько кэша они там накопили~",
        "Иду чистить браузеры! Не волнуйся, закладки я не трону... наверное~",
        "Навожу порядок в браузерах! Пару секунд — и все следы исчезнут~",
        "Чищу кэш и хвосты браузеров! Она давно просила генеральную уборку~"
    ];
    public static string BrowserCleaning => Pick(BrowserCleaningVariants);

    private static readonly string[] BrowserCleanNoneFoundVariants =
    [
        "Хм, ни одного браузера не нашла! Они от меня спрятались, что ли?",
        "Пусто! Ни один браузер не попался под руку~",
        "Не нашла профилей браузеров! Ты вообще в интернет выходишь?",
        "Браузеры не обнаружены! Они явно замаскировались~",
        "Ничего не нашла для чистки — браузеров на горизонте нет!"
    ];
    public static string BrowserCleanNoneFound => Pick(BrowserCleanNoneFoundVariants);

    private static readonly string[] BrowserCleanInvalidVariants =
    [
        "Эй, уточни, что чистить: «браузер кэш», «браузер история», «браузер данные» или всё сразу!",
        "Слишком расплывчато! Скажи: «браузер кэш», «браузер история» или «браузер данные»~",
        "Не поняла, что именно вымести! Укажи кэш, историю, данные или всё вместе~",
        "Уточни цель для браузера: кэш, история, данные или полная очистка!",
        "Он не угадал режим: скажи «браузер кэш», «история» или «данные»~"
    ];
    public static string BrowserCleanInvalid => Pick(BrowserCleanInvalidVariants);

    private static readonly string[] BrowserCleanFailedVariants =
    [
        "Браузеры упёрлись и не дают себя почистить! Может, он сейчас открыт?",
        "Не получилось вымести браузеры! Закрой их сначала, они держат файлы~",
        "Очистка браузеров сорвалась! Похоже, кто-то из них заблокировал профиль~",
        "Браузеры не отдают данные! Попробуй закрыть вкладки и повторить~",
        "Упс, доступ к файлам браузера закрыт! Проверь, не запущен ли он~"
    ];
    public static string BrowserCleanFailed => Pick(BrowserCleanFailedVariants);

    private static readonly string[] BrowserCleanDoneVariants =
    [
        "Готово! Почистила браузеров: {0}, минус {1} файлов ({2}). Никаких улик~",
        "Зачистка завершена: браузеров {0}, удалено {1} файлов ({2})! Чистота~",
        "Сделано! Прошла по {0} браузерам, вымела {1} файлов на {2}~",
        "Браузеры блестят: {0} шт., минус {1} файлов ({2})! Можешь спать спокойно~",
        "Уборка окончена! Обработано браузеров: {0}, убрано {1} файлов ({2})~"
    ];
    public static string BrowserCleanDone(int browserCount, int deletedFiles, string freedSize) =>
        PickFormat(BrowserCleanDoneVariants, browserCount, deletedFiles, freedSize);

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
            CapriPrankType.KeyboardLayoutSwap => KeyboardLayoutSwapPrankPhrases,
            _ => SelfReminderPhrases
        };
        return pool[random.Next(pool.Length)];
    }
}