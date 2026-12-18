using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class CommandTerminalWindow : Window
{
    private readonly Func<string, bool> _onExecuteCommand;
    private readonly ISoundPlayer? _sound;
    private readonly DispatcherTimer _scrollTimer;
    private long _scrollStartedAt;
    private double _scrollFrom;
    private double _scrollTo;
    private int _outputGeneration;

    public CommandTerminalWindow(Func<string, bool> onExecuteCommand, ISoundPlayer? sound = null)
    {
        InitializeComponent();
        _onExecuteCommand = onExecuteCommand;
        _sound = sound;

        _scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _scrollTimer.Tick += ScrollTimer_Tick;

        AppendLine("[CAPRI//TERMINAL_READY]");
        AppendLine("Введите команду без микрофона. Введите «help» для справки или «clear» для очистки.");
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, RootContentGrid);
        Loaded += (_, _) => CommandInputBox.Focus();
        Closed += (_, _) => _scrollTimer.Stop();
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
            ClearOutputWithGlitch();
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
        _outputGeneration++;
        if (!string.IsNullOrEmpty(OutputTextBlock.Text))
        {
            OutputTextBlock.Text += Environment.NewLine;
        }
        OutputTextBlock.Text += line;
        ScrollOutputToEndSmooth();
    }

    // Скролл к концу за 220 мс вместо прыжка: вывод дописывается часто (help — пачкой строк),
    // а глаз должен успевать следить за последней.
    private void ScrollOutputToEndSmooth()
    {
        if (WindowAnimationHelper.AreEffectsSuppressed)
        {
            _scrollTimer.Stop();
            OutputScrollViewer.ScrollToEnd();
            return;
        }

        OutputScrollViewer.UpdateLayout();
        double target = OutputScrollViewer.ScrollableHeight;
        if (target <= 0)
        {
            _scrollTimer.Stop();
            OutputScrollViewer.ScrollToEnd();
            return;
        }

        double current = OutputScrollViewer.VerticalOffset;
        if (Math.Abs(target - current) < 1.0)
        {
            _scrollTimer.Stop();
            return;
        }

        _scrollFrom = current;
        _scrollTo = target;
        _scrollStartedAt = Environment.TickCount64;
        _scrollTimer.Start();
    }

    private void ScrollTimer_Tick(object? sender, EventArgs e)
    {
        double progress = Math.Clamp((Environment.TickCount64 - _scrollStartedAt) / 220.0, 0.0, 1.0);
        double eased = 1.0 - Math.Pow(1.0 - progress, 3.0);
        OutputScrollViewer.ScrollToVerticalOffset(_scrollFrom + ((_scrollTo - _scrollFrom) * eased));
        if (progress >= 1.0)
        {
            _scrollTimer.Stop();
            OutputScrollViewer.ScrollToVerticalOffset(_scrollTo);
        }
    }

    // Очистка сначала гасит вывод глитчем; если за 140 мс успела прийти новая строка —
    // её не стираем (generation сверяется), просто возвращаем прозрачность.
    private void ClearOutputWithGlitch()
    {
        if (WindowAnimationHelper.AreEffectsSuppressed)
        {
            OutputTextBlock.Text = string.Empty;
            return;
        }

        WindowAnimationHelper.TriggerGlitch(this);
        int generationAtClear = _outputGeneration;
        var fade = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(140));
        fade.Completed += (_, _) =>
        {
            if (generationAtClear == _outputGeneration)
            {
                OutputTextBlock.Text = string.Empty;
            }
            OutputTextBlock.BeginAnimation(OpacityProperty, null);
            OutputTextBlock.Opacity = 1.0;
        };
        OutputTextBlock.BeginAnimation(OpacityProperty, fade);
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
