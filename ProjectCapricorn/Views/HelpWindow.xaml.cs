using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public sealed record HelpCommandItem(string Name, string Aliases, string Description, string? Example = null)
{
    public string AliasesText => $"Псевдонимы: {Aliases}";
    public bool HasExample => !string.IsNullOrWhiteSpace(Example);
    public IReadOnlyList<string> AliasTokens =>
        Aliases.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record HelpCommandCategory(string Title, IReadOnlyList<HelpCommandItem> Commands)
{
    public string CountBadge => $"{Commands.Count} CMD";
}

public partial class HelpWindow : Window, IDisposable
{
    private readonly SoundService? _sound;
    private readonly UpdateService _updateService;
    private CancellationTokenSource? _versionsCts;
    private bool _versionsLoaded;
    private bool _isLoadingVersions;
    private bool _disposed;

    public HelpWindow(SoundService? sound = null, UpdateService? updateService = null)
    {
        InitializeComponent();
        _sound = sound;
        _updateService = updateService ?? new UpdateService();
        CategoriesItemsControl.ItemsSource = GetCategories();
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
    }

    public static IReadOnlyList<HelpCommandCategory> GetCategories() =>
    [
        new HelpCommandCategory(
            "[01] ГОЛОС И ТЕРМИНАЛ",
            [
                new HelpCommandItem(
                    "Голосовое обращение (Wake-Word)",
                    "капри, каприкорн, capri, capricorn",
                    "Активирует диалоговое окно (5 сек) или выполняет слитную команду. Допустимые префиксы перед именем: эй, привет, слушай, ну, ок, hey, hello, hi.",
                    "«Эй, Капри, пауза»"),
                new HelpCommandItem(
                    "Справка терминала",
                    "help, ?",
                    "Выводит краткий список команд внутри текстового терминала.",
                    "help"),
                new HelpCommandItem(
                    "Очистка терминала",
                    "clear, cls",
                    "Очищает журнал вывода текстового терминала.",
                    "clear")
            ]),
        new HelpCommandCategory(
            "[02] МУЗЫКА (SPOTIFY / YT MUSIC)",
            [
                new HelpCommandItem(
                    "Пауза",
                    "пауза, стоп, останови, останови музыку, приостанови, замолчи, pause, stop",
                    "Приостанавливает воспроизведение текущего трека в выбранном музыкальном сервисе.",
                    "«Капри, пауза»"),
                new HelpCommandItem(
                    "Воспроизведение",
                    "играй, плей, продолжи, включи музыку, запусти, возобнови, play, resume",
                    "Запускает или возобновляет воспроизведение в выбранном музыкальном сервисе.",
                    "«Капри, играй»"),
                new HelpCommandItem(
                    "Следующий трек",
                    "следующий, следующий трек, следующая песня, дальше, вперед, скип, next, skip",
                    "Переключает воспроизведение на следующий трек.",
                    "«Капри, скип»"),
                new HelpCommandItem(
                    "Предыдущий трек",
                    "предыдущий, предыдущий трек, предыдущая песня, назад, верни, previous, prev, back",
                    "Возвращает воспроизведение на предыдущий трек.",
                    "«Капри, назад»"),
                new HelpCommandItem(
                    "Поиск трека",
                    "найди трек <запрос>, найди песню <запрос>, включи трек <запрос>, включи песню <запрос>, найди <запрос>, search <запрос>",
                    "Открывает поиск и запуск композиции в выбранном сервисе (Spotify или YouTube Music).",
                    "«Капри, найди трек Sonne»")
            ]),
        new HelpCommandCategory(
            "[03] ГРОМКОСТЬ ПК",
            [
                new HelpCommandItem(
                    "Отключить звук (Mute)",
                    "замуть, замутить, мут, выключи звук, без звука, тихо, mute",
                    "Отключает системный звук компьютера.",
                    "«Капри, замутить»"),
                new HelpCommandItem(
                    "Включить звук (Unmute)",
                    "размуть, размутить, анмут, включи звук, верни звук, unmute",
                    "Включает системный звук компьютера.",
                    "«Капри, размутить»"),
                new HelpCommandItem(
                    "Установить громкость",
                    "громкость <0–100>, громкость на <0–100>, поставь громкость <0–100>, поставь громкость на <0–100>, установи громкость <0–100>, установи громкость на <0–100>, сделай громкость <0–100>, volume <0–100>",
                    "Устанавливает точную громкость ПК (поддерживаются цифры и русские числительные).",
                    "«Капри, громкость 50»"),
                new HelpCommandItem(
                    "Увеличить громкость",
                    "громче, прибавь громкость, увеличь громкость, громкость больше, громкость вверх, volume up, громче на <N>, прибавь на <N>, увеличь на <N>, прибавь громкость на <N>, увеличь громкость на <N>, громкость больше на <N>, больше на <N>, volume up <N>",
                    "Повышает системную громкость на 10% (без числа) или на указанное значение <N>.",
                    "«Капри, больше на 15»"),
                new HelpCommandItem(
                    "Уменьшить громкость",
                    "тише, убавь громкость, уменьши громкость, громкость меньше, громкость вниз, volume down, тише на <N>, убавь на <N>, уменьши на <N>, убавь громкость на <N>, уменьши громкость на <N>, громкость меньше на <N>, меньше на <N>, volume down <N>",
                    "Понижает системную громкость на 10% (без числа) или на указанное значение <N>.",
                    "«Капри, тише на 10»")
            ]),
        new HelpCommandCategory(
            "[04] ПРОГРАММЫ, ПРОЦЕССЫ И ПОИСК",
            [
                new HelpCommandItem(
                    "Запуск программы",
                    "запусти <программа>, запустить <программа>, открой <программа>, открыть <программа>, включи программу <программа>, старт <программа>, launch <программа>, start <программа>, open <программа>, run <программа>",
                    "Находит до 5 подходящих программ на ПК (Пуск, Рабочий стол, App Paths, утилиты) и предлагает выбрать номер.",
                    "«Капри, запусти хром»"),
                new HelpCommandItem(
                    "Завершение процесса",
                    "убей <программа>, убить <программа>, закрой <программа>, закрыть <программа>, заверши <программа>, завершить <программа>, выруби <программа>, прибей <программа>, kill <программа>, close <программа>, terminate <программа>",
                    "Находит до 5 подходящих запущенных процессов (кроме системных) и предлагает выбрать номер для завершения.",
                    "«Капри, убей блокнот»"),
                new HelpCommandItem(
                    "Выбор варианта или отмена (1–5)",
                    "1–5, один..пять, первый..пятый, номер <1–5>, вариант <1–5>, отмена, отменить, отбой, стоп, не надо, нет, 0, cancel, abort",
                    "Используется в течение 30 секунд после команд «запусти» или «убей» (можно произносить без имени «Капри»).",
                    "«первый» / «отмена»"),
                new HelpCommandItem(
                    "Поиск в Google",
                    "гугл <запрос>, загугли <запрос>, погугли <запрос>, найди в гугле <запрос>, найди в google <запрос>, поиск в гугле <запрос>, google <запрос>",
                    "Открывает страницу результатов поиска Google в браузере по умолчанию.",
                    "«Капри, загугли погода»")
            ]),
        new HelpCommandCategory(
            "[05] ПИТАНИЕ ПК",
            [
                new HelpCommandItem(
                    "Выключить компьютер",
                    "питание выключить, питание выключи, питание выключение, питание shutdown, питание off",
                    "Завершает работу Windows и выключает ПК. Также работают префиксы «система ...» и «power ...».",
                    "«Капри, питание выключить»"),
                new HelpCommandItem(
                    "Перезагрузить компьютер",
                    "питание перезагрузить, питание перезагрузи, питание перезагрузка, питание ребут, питание restart, питание reboot",
                    "Выполняет перезагрузку ПК. Также работают префиксы «система ...» и «power ...».",
                    "«Капри, питание ребут»"),
                new HelpCommandItem(
                    "Блокировать сеанс",
                    "питание блокировать, питание заблокировать, питание блокировка, питание заблокируй, питание блок, питание lock",
                    "Блокирует текущий сеанс Windows (экран блокировки). Также работают префиксы «система ...» и «power ...».",
                    "«Капри, питание блок»")
            ]),
        new HelpCommandCategory(
            "[06] ОБСЛУЖИВАНИЕ И ОБНОВЛЕНИЯ",
            [
                new HelpCommandItem(
                    "Аудит реестра",
                    "реестр, проверь реестр, аудит реестра, битые пути, registry",
                    "Сканирует реестр (строго чтение) и выводит битые, аномальные и мусорные пути в терминал.",
                    "«Капри, реестр»"),
                new HelpCommandItem(
                    "Очистка TEMP",
                    "отчистить, очистить, очистка, очисти, удали временные файлы, clean, cleanup, clear temp",
                    "Удаляет временные файлы из каталогов TEMP и %TEMP%, пропуская заблокированные системой.",
                    "«Капри, отчистить»"),
                new HelpCommandItem(
                    "Проверка обновлений (OTA)",
                    "обновление, обнови, обновись, проверь обновления, проверить обновления, update, check updates",
                    "Проверяет наличие новой версии Project Capricorn на GitHub Releases.",
                    "«Капри, обновление»")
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

    private void HelpTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, HelpTabControl)) return;
        if (IsLoaded) _sound?.Play(SoundEffect.TabSwitch);

        if (ReferenceEquals(HelpTabControl.SelectedItem, VersionsTabItem) && !_versionsLoaded && !_isLoadingVersions)
        {
            _ = LoadVersionsAsync();
        }
    }

    private void RetryVersionsButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (!_isLoadingVersions)
        {
            _ = LoadVersionsAsync();
        }
    }

    private async Task LoadVersionsAsync()
    {
        _isLoadingVersions = true;
        _versionsCts?.Cancel();
        _versionsCts?.Dispose();
        _versionsCts = new CancellationTokenSource();
        CancellationToken ct = _versionsCts.Token;

        VersionsStatusPanel.Visibility = Visibility.Visible;
        RetryVersionsButton.Visibility = Visibility.Collapsed;
        VersionsStatusText.Text = "Загрузка списка релизов с GitHub...";

        try
        {
            IReadOnlyList<ReleaseHistoryItem> releases = await _updateService.GetReleaseHistoryAsync(App.AppVersion, ct);
            if (_disposed) return;

            ReleasesItemsControl.ItemsSource = releases;
            _versionsLoaded = true;
            if (releases.Count == 0)
            {
                VersionsStatusText.Text = "Опубликованные релизы не найдены.";
            }
            else
            {
                VersionsStatusPanel.Visibility = Visibility.Collapsed;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (_disposed) return;
            VersionsStatusText.Text = $"Не удалось загрузить релизы: {ex.Message}";
            RetryVersionsButton.Visibility = Visibility.Visible;
        }
        finally
        {
            _isLoadingVersions = false;
        }
    }

    private void ReleaseNotesBox_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is RichTextBox box && box.DataContext is ReleaseHistoryItem item)
        {
            box.Document = MarkdownFlowDocumentRenderer.Render(item.ReleaseNotes);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _versionsCts?.Cancel();
        _versionsCts?.Dispose();
        _versionsCts = null;
        GC.SuppressFinalize(this);
    }
}