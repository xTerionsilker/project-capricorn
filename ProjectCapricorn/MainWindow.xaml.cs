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

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsService.Load();
        ApplyScale(_settings.ScalePercent);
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
