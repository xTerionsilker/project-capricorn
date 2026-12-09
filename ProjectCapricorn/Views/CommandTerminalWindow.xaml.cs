using System.Windows;
using System.Windows.Input;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class CommandTerminalWindow : Window
{
    private readonly Func<string, bool> _onExecuteCommand;
    private readonly ISoundPlayer? _sound;

    public CommandTerminalWindow(Func<string, bool> onExecuteCommand, ISoundPlayer? sound = null)
    {
        InitializeComponent();
        _onExecuteCommand = onExecuteCommand;
        _sound = sound;

        AppendLine("[CAPRI//TERMINAL_READY]");
        AppendLine("Введите команду без микрофона. Введите «help» для справки или «clear» для очистки.");
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, RootContentGrid);
        Loaded += (_, _) => CommandInputBox.Focus();
    }

    private void RunButton_Click(object sender, RoutedEventArgs e)
    {
        SubmitCurrentCommand();
    }

    private void CommandInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            SubmitCurrentCommand();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void SubmitCurrentCommand()
    {
        string rawInput = CommandInputBox.Text.Trim();
        if (string.IsNullOrEmpty(rawInput)) return;

        CommandInputBox.Clear();
        AppendLine($"> {rawInput}");

        string normalized = rawInput.ToLowerInvariant();
        if (normalized is "help" or "?")
        {
            _sound?.Play(SoundEffect.UiClick);
            PrintHelp();
            return;
        }

        if (normalized is "clear" or "cls")
        {
            _sound?.Play(SoundEffect.UiClick);
            OutputTextBlock.Text = string.Empty;
            return;
        }

        bool executed = _onExecuteCommand(rawInput);
        AppendLine(executed ? "[OK] Команда выполнена." : "[ERR] Команда не распознана.");
    }

    private void PrintHelp()
    {
        AppendLine("Доступные команды:");
        AppendLine("  пауза / играй / следующий / предыдущий — управление музыкой");
        AppendLine("  найди <трек> — поиск трека в Spotify");
        AppendLine("  гугл <запрос> (загугли, погугли, google) — поиск в Google");
        AppendLine("  ютуб / ютуб история / ютуб <запрос> — YouTube, история или поиск (выбор 1–5)");
        AppendLine("  обновление (обнови, update) — проверить обновления (установка — [ADMIN])");
        AppendLine("  реестр — найти битые/аномальные/мусорные пути в реестре");
        AppendLine("  отчистить — удалить временные файлы из TEMP и %TEMP%");
        AppendLine("  замутить / размутить / громкость <0-100> / больше на <N> / меньше на <N> — громкость ПК");
        AppendLine("  питание <выключить | перезагрузить | блокировать> — питание ПК");
        AppendLine("  запусти <программа> (открой, launch, start) — запуск программы (выбор 1–5 или отмена)");
        AppendLine("  убей <программа> (убить, закрой, kill) — завершение процесса (выбор 1–5 или отмена)");
        AppendLine("  фокус (тишина, focus) — режим «не беспокоить»; паника — мгновенный откат");
        AppendLine("  нагрузка (телеметрия, perf) — сводка CPU / GPU / RAM / диск / сеть / t°");
        AppendLine("  clear / cls — очистить вывод");
    }

    public void AppendOutput(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Dispatcher.Invoke(() => AppendLine(text));
    }

    private void AppendLine(string line)
    {
        if (!string.IsNullOrEmpty(OutputTextBlock.Text))
        {
            OutputTextBlock.Text += Environment.NewLine;
        }
        OutputTextBlock.Text += line;
        OutputScrollViewer.ScrollToEnd();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        Close();
    }
}
