using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using ProjectCapricorn.Models;

namespace ProjectCapricorn;

public partial class SettingsWindow : Window
{
    public static readonly double[] AllowedScales = [25, 50, 75, 100, 125, 150, 200, 250];
    public static readonly int[] AllowedTimeouts = [3, 5, 10];
    public static readonly ScreenGlitchLevel[] AllowedGlitchLevels =
    [
        ScreenGlitchLevel.Off,
        ScreenGlitchLevel.Weak,
        ScreenGlitchLevel.Medium,
        ScreenGlitchLevel.Strong,
        ScreenGlitchLevel.Horrible
    ];
    public static readonly string[] GlitchLevelLabels = ["Выкл", "Слабые", "Средние", "Сильные", "Ужасные"];
    public static readonly SpeechRecognitionEngine[] AllowedSpeechEngines =
    [
        SpeechRecognitionEngine.Vosk,
        SpeechRecognitionEngine.Whisper,
        SpeechRecognitionEngine.Sherpa
    ];
    public static readonly string[] SpeechEngineLabels = ["VOSK", "WHISPER", "SHERPA"];

    private readonly Action<double> _onScaleChanged;
    private readonly Action<int> _onTimeoutChanged;
    private readonly Action<ScreenGlitchLevel> _onGlitchLevelChanged;
    private readonly Action<SpeechRecognitionEngine> _onSpeechEngineChanged;
    private readonly Action<bool, double> _onSoundSettingsChanged;
    private bool _isInitialized;
    private bool _isClosing;

    public SettingsWindow(
        double currentScale,
        int currentTimeout,
        ScreenGlitchLevel currentGlitchLevel,
        SpeechRecognitionEngine currentSpeechEngine,
        bool currentSoundEnabled,
        double currentSoundVolume,
        Action<double> onScaleChanged,
        Action<int> onTimeoutChanged,
        Action<ScreenGlitchLevel> onGlitchLevelChanged,
        Action<SpeechRecognitionEngine> onSpeechEngineChanged,
        Action<bool, double> onSoundSettingsChanged)
    {
        InitializeComponent();
        _onScaleChanged = onScaleChanged;
        _onTimeoutChanged = onTimeoutChanged;
        _onGlitchLevelChanged = onGlitchLevelChanged;
        _onSpeechEngineChanged = onSpeechEngineChanged;
        _onSoundSettingsChanged = onSoundSettingsChanged;

        ScaleSlider.Maximum = AllowedScales.Length - 1;
        int scaleIndex = Array.IndexOf(AllowedScales, currentScale);
        if (scaleIndex < 0) scaleIndex = 3;
        ScaleSlider.Value = scaleIndex;
        ScaleLabel.Text = $"[{AllowedScales[scaleIndex]}%]";

        TimeoutSlider.Maximum = AllowedTimeouts.Length - 1;
        int timeoutIndex = Array.IndexOf(AllowedTimeouts, currentTimeout);
        if (timeoutIndex < 0) timeoutIndex = 1;
        TimeoutSlider.Value = timeoutIndex;
        TimeoutLabel.Text = $"[{AllowedTimeouts[timeoutIndex]} сек]";

        GlitchSlider.Maximum = AllowedGlitchLevels.Length - 1;
        int glitchIndex = Array.IndexOf(AllowedGlitchLevels, currentGlitchLevel);
        if (glitchIndex < 0) glitchIndex = 0;
        GlitchSlider.Value = glitchIndex;
        GlitchLabel.Text = $"[{GlitchLevelLabels[glitchIndex]}]";

        SpeechEngineComboBox.ItemsSource = SpeechEngineLabels;
        int speechIndex = Array.IndexOf(AllowedSpeechEngines, currentSpeechEngine);
        SpeechEngineComboBox.SelectedIndex = speechIndex >= 0 ? speechIndex : 0;

        SoundEnabledCheckBox.IsChecked = currentSoundEnabled;
        int volumePercent = (int)Math.Round(Math.Clamp(currentSoundVolume, 0.0, 1.0) * 100);
        SoundVolumeSlider.Value = volumePercent;
        SoundVolumeLabel.Text = currentSoundEnabled ? $"[{volumePercent}%]" : "[MUTE]";

        _isInitialized = true;

        Loaded += (_, _) => PlayGlitchOpenAnimation();
    }

    private void PlayGlitchOpenAnimation()
    {
        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(110))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(130))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(70))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220))));

        BeginAnimation(OpacityProperty, opAnim);
        WindowTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, xAnim);
        WindowScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, yAnim);
    }

    private void PlayGlitchCloseAnimation(Action onComplete)
    {
        var opAnim = new DoubleAnimationUsingKeyFrames();
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        opAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var xAnim = new DoubleAnimationUsingKeyFrames();
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(7, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(-5, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        xAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        var yAnim = new DoubleAnimationUsingKeyFrames();
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.2, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100))));
        yAnim.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));

        opAnim.Completed += (_, _) => onComplete();

        BeginAnimation(OpacityProperty, opAnim);
        WindowTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, xAnim);
        WindowScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, yAnim);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_isClosing)
        {
            e.Cancel = true;
            _isClosing = true;
            PlayGlitchCloseAnimation(() => Close());
            return;
        }
        base.OnClosing(e);
    }

    private void ScaleSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedScales.Length)
        {
            double scale = AllowedScales[index];
            ScaleLabel.Text = $"[{scale}%]";
            _onScaleChanged(scale);
        }
    }

    private void TimeoutSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedTimeouts.Length)
        {
            int timeout = AllowedTimeouts[index];
            TimeoutLabel.Text = $"[{timeout} сек]";
            _onTimeoutChanged(timeout);
        }
    }

    private void GlitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        int index = (int)Math.Round(e.NewValue);
        if (index >= 0 && index < AllowedGlitchLevels.Length)
        {
            ScreenGlitchLevel level = AllowedGlitchLevels[index];
            GlitchLabel.Text = $"[{GlitchLevelLabels[index]}]";
            _onGlitchLevelChanged(level);
        }
    }

    private void SpeechEngineComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!_isInitialized) return;
        int index = SpeechEngineComboBox.SelectedIndex;
        if (index >= 0 && index < AllowedSpeechEngines.Length)
        {
            _onSpeechEngineChanged(AllowedSpeechEngines[index]);
        }
    }

    private void SoundEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_isInitialized) return;
        NotifySoundChanged();
    }

    private void SoundVolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isInitialized) return;
        NotifySoundChanged();
    }

    private void NotifySoundChanged()
    {
        bool enabled = SoundEnabledCheckBox.IsChecked == true;
        int percent = (int)Math.Round(SoundVolumeSlider.Value);
        SoundVolumeLabel.Text = enabled ? $"[{percent}%]" : "[MUTE]";
        _onSoundSettingsChanged(enabled, percent / 100.0);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ExitAppButton_Click(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
