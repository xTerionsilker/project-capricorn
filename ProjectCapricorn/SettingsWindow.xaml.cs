using System;
using System.Windows;
using System.Windows.Input;

namespace ProjectCapricorn;

public partial class SettingsWindow : Window
{
    public static readonly double[] AllowedScales = [25, 50, 75, 100, 125, 150, 200, 250];

    private readonly Action<double> _onScaleChanged;
    private bool _isInitialized;

    public SettingsWindow(double currentScale, Action<double> onScaleChanged)
    {
        InitializeComponent();
        _onScaleChanged = onScaleChanged;

        ScaleSlider.Maximum = AllowedScales.Length - 1;
        int index = Array.IndexOf(AllowedScales, currentScale);
        if (index < 0) index = 3; // По умолчанию 100% (индекс 3)

        ScaleSlider.Value = index;
        ScaleLabel.Text = $"{AllowedScales[index]}%";
        _isInitialized = true;
    }

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;

        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedScales.Length)
        {
            double scale = AllowedScales[index];
            ScaleLabel.Text = $"{scale}%";
            _onScaleChanged(scale);
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ExitAppButton_Click(object sender, RoutedEventArgs e)
    {
        Application.Current.Shutdown();
    }
}
