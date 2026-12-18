using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class ReminderAlertWindow : Window
{
    private static readonly TimeSpan CloseSnoozeDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RepeatSoundInterval = TimeSpan.FromSeconds(15);

    private readonly PlannerAlert _alert;
    private readonly ISoundPlayer? _sound;
    private readonly Action _onAcknowledge;
    private readonly Action<TimeSpan> _onSnooze;
    private readonly Action? _onOpenPlanner;
    private readonly DispatcherTimer _repeatTimer;
    private bool _handled;
    private bool _silentClose;
    private bool _repeatPingHigh;

    public ReminderAlertWindow(
        PlannerAlert alert,
        ISoundPlayer? sound,
        Action onAcknowledge,
        Action<TimeSpan> onSnooze,
        Action? onOpenPlanner = null)
    {
        ArgumentNullException.ThrowIfNull(alert);
        _alert = alert;
        _sound = sound;
        _onAcknowledge = onAcknowledge ?? throw new ArgumentNullException(nameof(onAcknowledge));
        _onSnooze = onSnooze ?? throw new ArgumentNullException(nameof(onSnooze));
        _onOpenPlanner = onOpenPlanner;
        InitializeComponent();

        DateTime now = DateTime.Now;
        bool isReminder = alert.Kind == PlannerAlertKind.Reminder;
        AlertKindRun.Text = isReminder ? "[ALERT//REMINDER] " : "[ALERT//CALENDAR] ";
        TitleText.Text = alert.Title;

        DateTime when = alert.OccurrenceStart ?? alert.ScheduledAt;
        string whenText = PlannerTextFormatter.FormatWhen(when, now);
        string relative = PlannerTextFormatter.FormatRelative(alert.ScheduledAt, now);
        WhenText.Text = alert.IsOverdue ? $"{whenText} · {relative}" : whenText;
        PhraseText.Text = isReminder
            ? CapriPhrases.ReminderFired(alert.Title)
            : CapriPhrases.CalendarFired(alert.Title, whenText);

        if (!string.IsNullOrWhiteSpace(alert.Notes))
        {
            NotesText.Text = alert.Notes;
        }

        FireCountText.Text = "FIRE";

        _repeatTimer = new DispatcherTimer { Interval = RepeatSoundInterval };
        _repeatTimer.Tick += (_, _) =>
        {
            _sound?.Play(_repeatPingHigh ? SoundEffect.GlitchBurst : SoundEffect.WakePing);
            _repeatPingHigh = !_repeatPingHigh;
            PlayRepeatPulse();
            if (!IsActive) Activate();
        };

        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, RootContentGrid);
        Closing += ReminderAlertWindow_Closing;
        Closed += (_, _) => _repeatTimer.Stop();
        Loaded += (_, _) =>
        {
            _sound?.Play(SoundEffect.WakePing);
            PlayRepeatPulse();
            _repeatTimer.Start();
            AckBtn.Focus();
        };
    }

    // Повторный пинг каждые 15 с: звук дублируется глитч-бёрстом окна и миганием FIRE.
    private void PlayRepeatPulse()
    {
        WindowAnimationHelper.TriggerGlitch(this);
        if (WindowAnimationHelper.AreEffectsSuppressed) return;

        var pulse = new DoubleAnimationUsingKeyFrames();
        pulse.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        pulse.KeyFrames.Add(new LinearDoubleKeyFrame(0.15, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        pulse.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240))));
        pulse.KeyFrames.Add(new LinearDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(340))));
        pulse.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(500))));

        bool finished = false;
        pulse.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            FireCountText.BeginAnimation(OpacityProperty, null);
            FireCountText.Opacity = 1.0;
        };
        FireCountText.BeginAnimation(OpacityProperty, pulse);
    }

    public void CloseSilently()
    {
        _silentClose = true;
        SafeClose();
    }

    private void SafeClose()
    {
        try
        {
            Close();
        }
        catch (InvalidOperationException)
        {
            // Окно уже закрыто колбэком координатора во время обработки кнопки
        }
    }

    private void ReminderAlertWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _repeatTimer.Stop();
        if (_handled || _silentClose) return;

        _handled = true;
        _onSnooze(CloseSnoozeDelay);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            SnoozeAndClose(CloseSnoozeDelay);
        }
    }

    private void AckButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.CmdOk);
        _handled = true;
        _onAcknowledge();
        SafeClose();
    }

    private void Snooze10Button_Click(object sender, RoutedEventArgs e) => SnoozeAndClose(TimeSpan.FromMinutes(10));

    private void Snooze60Button_Click(object sender, RoutedEventArgs e) => SnoozeAndClose(TimeSpan.FromMinutes(60));

    private void CloseButton_Click(object sender, RoutedEventArgs e) => SnoozeAndClose(CloseSnoozeDelay);

    private void OpenPlannerButton_Click(object sender, RoutedEventArgs e)
    {
        _handled = true;
        try
        {
            _onOpenPlanner?.Invoke();
        }
        finally
        {
            _onSnooze(CloseSnoozeDelay);
            SafeClose();
        }
    }

    private void SnoozeAndClose(TimeSpan delay)
    {
        if (_handled) return;
        _sound?.Play(SoundEffect.UiClick);
        _handled = true;
        _onSnooze(delay);
        SafeClose();
    }
}
