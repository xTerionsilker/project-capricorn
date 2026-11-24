using System.Windows;
using System.Windows.Input;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn;

public partial class MainWindow : Window
{
    private const double BaseSize = 256.0;
    private readonly SettingsService _settingsService = new();
    private readonly AppSettings _settings;
    private SettingsWindow? _activeSettingsWindow;

    private readonly SpeechBubbleService _bubbleService = new();
    private readonly SpotifyMediaService _spotifyService = new();
    private readonly WakeWordDetector _wakeWordDetector = new();
    private readonly CommandDispatcher _commandDispatcher;
    private readonly VoskSpeechRecognitionService _speechService = new();

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsService.Load();
        _commandDispatcher = new CommandDispatcher(_spotifyService, _bubbleService);

        ApplyScale(_settings.ScalePercent);

        Loaded += MainWindow_Loaded;
        LocationChanged += (_, _) => UpdateBubblePosition();
        SizeChanged += (_, _) => UpdateBubblePosition();
        Closed += MainWindow_Closed;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateBubblePosition();

        _speechService.StatusReported += (msg, status) =>
        {
            _bubbleService.Show(msg, "[CAPRI//VOICE]", status, 3);
        };

        _speechService.SpeechRecognized += OnSpeechRecognized;

        _ = Task.Run(async () =>
        {
            try
            {
                await _speechService.InitializeAndStartAsync();
            }
            catch (Exception ex)
            {
                _bubbleService.Show($"Ошибка голосового модуля: {ex.Message}", "[CAPRI//ERROR]", "FAIL", 4);
            }
        });
    }

    private void OnSpeechRecognized(string rawText)
    {
        if (_wakeWordDetector.ProcessInput(rawText, out string? commandText, out bool isWakeTriggered))
        {
            if (isWakeTriggered && string.IsNullOrEmpty(commandText))
            {
                _bubbleService.Show("Капри слушает...", "[CAPRI//LISTEN]", "ACTIVE", 5);
            }
            else if (!string.IsNullOrEmpty(commandText))
            {
                _commandDispatcher.Execute(commandText);
            }
        }
    }
    private void UpdateBubblePosition()
    {
        double width = CharacterImage.Width > 0 ? CharacterImage.Width : ActualWidth;
        double height = CharacterImage.Height > 0 ? CharacterImage.Height : ActualHeight;
        _bubbleService.UpdatePosition(Left, Top, width, height);
    }

    private void MainWindow_Closed(object? sender, EventArgs e)
    {
        _speechService.Dispose();
        _bubbleService.Close();
    }

    private void ApplyScale(double scalePercent)
    {
        double newSize = BaseSize * (scalePercent / 100.0);

        if (IsLoaded && ActualWidth > 0 && ActualHeight > 0)
        {
            double centerX = Left + (ActualWidth / 2.0);
            double centerY = Top + (ActualHeight / 2.0);

            CharacterImage.Width = newSize;
            CharacterImage.Height = newSize;

            Left = centerX - (newSize / 2.0);
            Top = centerY - (newSize / 2.0);
        }
        else
        {
            CharacterImage.Width = newSize;
            CharacterImage.Height = newSize;
        }

        UpdateBubblePosition();
    }

    private void OnScaleChanged(double scalePercent)
    {
        _settings.ScalePercent = scalePercent;
        ApplyScale(scalePercent);
        _settingsService.Save(_settings);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
            UpdateBubblePosition();
        }
    }

    private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_activeSettingsWindow != null && _activeSettingsWindow.IsLoaded)
        {
            _activeSettingsWindow.Activate();
            return;
        }

        _activeSettingsWindow = new SettingsWindow(_settings.ScalePercent, OnScaleChanged);
        _activeSettingsWindow.Closed += (_, _) => _activeSettingsWindow = null;
        _activeSettingsWindow.Show();
    }
}
