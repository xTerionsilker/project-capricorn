using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class WinlockerOverlayWindow : Window
{
    private static readonly string[] TauntErrors =
    [
        "[ACCESS_DENIED] НЕВЕРНЫЙ КЛЮЧ // Я ЖЕ ГОВОРИЛА, ЧТО ПАРОЛЬ НИКТО НЕ ЗНАЕТ~",
        "[AUTH_FAILURE] МИМО! ПОПРОБУЙ ЕЩЁ РАЗ... ИЛИ ПРОСТО ПОДОЖДИ~",
        "[SECURITY_ALERT] НЕ УГАДАЛ! КАПРИ ВСЁ ВИДИТ И СМЕЁТСЯ~"
    ];

    private readonly string _secretPassword;
    private readonly TimeSpan _duration;
    private readonly SoundService? _soundService;
    private readonly DateTimeOffset _expiresAtUtc;
    private readonly DispatcherTimer _countdownTimer;
    private int _failedAttempts;
    private bool _allowClose;

    public WinlockerOverlayWindow(
        Rect boundsDip,
        TimeSpan duration,
        string secretPassword,
        SoundService? soundService)
    {
        InitializeComponent();

        _duration = duration;
        _secretPassword = secretPassword;
        _soundService = soundService;
        _expiresAtUtc = DateTimeOffset.UtcNow.Add(duration);

        Left = boundsDip.Left;
        Top = boundsDip.Top;
        Width = boundsDip.Width;
        Height = boundsDip.Height;

        _countdownTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _countdownTimer.Tick += CountdownTimer_Tick;

        SourceInitialized += (_, _) => WindowClickThroughHelper.HideFromTaskSwitcher(this);
        Loaded += WinlockerOverlayWindow_Loaded;
        Closed += (_, _) => _countdownTimer.Stop();
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    private void WinlockerOverlayWindow_Loaded(object sender, RoutedEventArgs e)
    {
        WindowAnimationHelper.AttachAmbientGlitch(
            this,
            CardTranslate,
            CardRoot,
            maxShiftX: 4.5);
        UpdateCountdownDisplay();
        _countdownTimer.Start();
        _soundService?.Play(SoundEffect.GlitchBurst);
        Activate();
        PasswordInputBox.Focus();
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        if (UpdateCountdownDisplay())
        {
            _countdownTimer.Stop();
            ForceClose();
        }
    }

    private bool UpdateCountdownDisplay()
    {
        TimeSpan remaining = _expiresAtUtc - DateTimeOffset.UtcNow;
        if (remaining <= TimeSpan.Zero)
        {
            CountdownText.Text = "00:00";
            CountdownProgressBar.Value = 0;
            return true;
        }

        int totalSeconds = Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds));
        CountdownText.Text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        double progress = _duration.TotalMilliseconds > 0
            ? Math.Clamp(remaining.TotalMilliseconds / _duration.TotalMilliseconds * 100.0, 0, 100)
            : 0;
        CountdownProgressBar.Value = progress;
        return false;
    }

    private void TrySubmitPassword()
    {
        string entered = PasswordInputBox.Password;
        if (string.Equals(entered, _secretPassword, StringComparison.Ordinal))
        {
            ForceClose();
            return;
        }

        _failedAttempts++;
        AttemptCounterText.Text = $"ATTEMPTS: {_failedAttempts}";
        ErrorStatusText.Text = TauntErrors[_failedAttempts % TauntErrors.Length];
        PasswordInputBox.Clear();
        PasswordInputBox.Focus();
        _soundService?.Play(SoundEffect.CmdError);
    }

    private void UnlockButton_Click(object sender, RoutedEventArgs e) => TrySubmitPassword();

    private void PasswordInputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            TrySubmitPassword();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape || (e.Key == Key.System && e.SystemKey == Key.F4))
        {
            e.Handled = true;
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
        }
    }
}