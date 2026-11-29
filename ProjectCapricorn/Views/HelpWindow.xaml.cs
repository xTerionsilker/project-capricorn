using System.Windows;
using System.Windows.Input;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public sealed record HelpCommandItem(string Name, string Aliases, string Description)
{
    public string AliasesText => $"Псевдонимы: {Aliases}";
}

public sealed record HelpCommandCategory(string Title, IReadOnlyList<HelpCommandItem> Commands);

public partial class HelpWindow : Window
{
    private readonly SoundService? _sound;

    public HelpWindow(SoundService? sound = null)
    {
        InitializeComponent();
        _sound = sound;
        CategoriesItemsControl.ItemsSource = GetCategories();
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
    }

    public static IReadOnlyList<HelpCommandCategory> GetCategories() =>
    [
        new HelpCommandCategory(
            "[01] МУЗЫКА И SPOTIFY",
            [
                new HelpCommandItem(
                    "Пауза",
                    "пауза, стоп, останови, останови музыку, приостанови, замолчи, pause, stop",
                    "Приостанавливает воспроизведение текущего трека в Spotify."),
                new HelpCommandItem(
                    "Воспроизведение",
                    "играй, плей, продолжи, включи музыку, запусти, возобнови, play, resume",
                    "Запускает или возобновляет воспроизведение в Spotify."),
                new HelpCommandItem(
                    "Следующий трек",
                    "следующий, следующий трек, следующая песня, дальше, вперед, скип, next, skip",
                    "Переключает воспроизведение на следующий трек."),
                new HelpCommandItem(
                    "Предыдущий трек",
                    "предыдущий, предыдущий трек, предыдущая песня, назад, верни, previous, prev, back",
                    "Возвращает воспроизведение на предыдущий трек."),
                new HelpCommandItem(
                    "Поиск трека",
                    "найди трек <запрос>, найди песню <запрос>, включи трек <запрос>, включи песню <запрос>, найди <запрос>, search <запрос>",
                    "Открывает поиск и запуск композиции в Spotify.")
            ]),
        new HelpCommandCategory(
            "[02] ПОИСК В ИНТЕРНЕТЕ",
            [
                new HelpCommandItem(
                    "Поиск в Google",
                    "гугл <запрос>, загугли <запрос>, погугли <запрос>, найди в гугле <запрос>, найди в google <запрос>, поиск в гугле <запрос>, google <запрос>",
                    "Открывает страницу результатов Google в браузере по умолчанию.")
            ]),
        new HelpCommandCategory(
            "[03] ГРОМКОСТЬ ПК",
            [
                new HelpCommandItem(
                    "Отключить звук (Mute)",
                    "замуть, замутить, мут, выключи звук, без звука, тихо, mute",
                    "Отключает системный звук компьютера."),
                new HelpCommandItem(
                    "Включить звук (Unmute)",
                    "размуть, размутить, анмут, включи звук, верни звук, unmute",
                    "Включает системный звук компьютера."),
                new HelpCommandItem(
                    "Установить громкость",
                    "громкость <0–100>, громкость на <0–100>, поставь громкость <0–100>, поставь громкость на <0–100>, установи громкость <0–100>, установи громкость на <0–100>, сделай громкость <0–100>, volume <0–100>",
                    "Устанавливает точную громкость ПК (поддерживаются цифры и русские числительные)."),
                new HelpCommandItem(
                    "Увеличить громкость",
                    "громче, прибавь громкость, увеличь громкость, громкость больше, громкость вверх, volume up (+10%); громче на <N>, прибавь на <N>, увеличь на <N>, прибавь громкость на <N>, увеличь громкость на <N>, громкость больше на <N>, больше на <N>, volume up <N>",
                    "Повышает системную громкость на 10% или на указанное значение."),
                new HelpCommandItem(
                    "Уменьшить громкость",
                    "тише, убавь громкость, уменьши громкость, громкость меньше, громкость вниз, volume down (-10%); тише на <N>, убавь на <N>, уменьши на <N>, убавь громкость на <N>, уменьши громкость на <N>, громкость меньше на <N>, меньше на <N>, volume down <N>",
                    "Понижает системную громкость на 10% или на указанное значение.")
            ]),
        new HelpCommandCategory(
            "[04] СИСТЕМА И ПИТАНИЕ ПК",
            [
                new HelpCommandItem(
                    "Питание: Выключить",
                    "питание выключить, питание выключи, питание выключение, питание shutdown, питание off (также префиксы: система, power)",
                    "Завершает работу и выключает компьютер."),
                new HelpCommandItem(
                    "Питание: Перезагрузить",
                    "питание перезагрузить, питание перезагрузи, питание перезагрузка, питание ребут, питание restart, питание reboot",
                    "Выполняет перезагрузку компьютера."),
                new HelpCommandItem(
                    "Питание: Блокировать",
                    "питание блокировать, питание заблокировать, питание блокировка, питание заблокируй, питание блок, питание lock",
                    "Блокирует текущий сеанс Windows (экран блокировки)."),
                new HelpCommandItem(
                    "Аудит реестра",
                    "реестр, проверь реестр, аудит реестра, битые пути, registry",
                    "Сканирует реестр (только чтение) и выводит битые, аномальные и мусорные пути в терминал."),
                new HelpCommandItem(
                    "Очистка TEMP",
                    "отчистить, очистить, очистка, очисти, удали временные файлы, clean, cleanup, clear temp",
                    "Удаляет временные файлы из каталогов TEMP и %TEMP%."),
                new HelpCommandItem(
                    "Проверка обновлений",
                    "обновление, обнови, обновись, проверь обновления, проверить обновления, update, check updates",
                    "Проверяет наличие новой версии Project Capricorn на GitHub Releases.")
            ]),
        new HelpCommandCategory(
            "[05] ГОЛОС И ТЕРМИНАЛ",
            [
                new HelpCommandItem(
                    "Голосовое обращение",
                    "Капри, Каприкорн, Capri, Capricorn",
                    "Активирует диалоговое окно (5 сек) или выполняет слитную команду (например: «Капри, питание блокировать»)."),
                new HelpCommandItem(
                    "Справка терминала",
                    "help, ?",
                    "Выводит краткий список команд внутри текстового терминала."),
                new HelpCommandItem(
                    "Очистка терминала",
                    "clear, cls",
                    "Очищает журнал вывода текстового терминала.")
            ])
    ];

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        Close();
    }

    private void CategoryExpander_Toggled(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
    }
}