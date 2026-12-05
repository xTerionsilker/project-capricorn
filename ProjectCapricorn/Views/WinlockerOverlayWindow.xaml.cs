using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class WinlockerOverlayWindow : Window
{
    private static readonly string[] TauntErrors =
    [
        "[ACCESS_DENIED] НЕВЕРНЫЙ КЛЮЧ // ПОПРОБУЙ ЛУЧШЕ ВЗЛОМАТЬ МАТРИЦУ~",
        "[AUTH_FAILURE] МИМО! КАПРИ ВСЁ ВИДИТ И ХИХИКАЕТ~",
        "[SECURITY_ALERT] ОШИБКА ДОСТУПА // СОБЕРИСЬ, ОПЕРАТОР!",
        "[KEY_REJECTED] ДАЖЕ ПОДСКАЗКУ ДЛЯ СЛАБАКОВ НЕ ПЕРЕПЕЧАТАЛ?!",
        "[LOCK_ACTIVE] НЕ УГАДАЛ~ ПОПРОБУЙ ЕЩЁ, ЭТО ЗАБАВНО!"
    ];

    private static SolidColorBrush NodeIdleBg => CapriPalette.PanelDark;
    private static SolidColorBrush NodeIdleBorder => CapriPalette.ElectricBlue;
    private static SolidColorBrush NodeIdleFg => CapriPalette.GhostWhite;
    private static SolidColorBrush NodeSignalBg => CapriPalette.ElectricBlue;
    private static SolidColorBrush NodeHitBg => CapriPalette.NeonGreen;
    private static SolidColorBrush NodeMissBg => CapriPalette.HazardRed;
    private static SolidColorBrush DarkTextFg => CapriPalette.DeepVoid;

    private const int MaxReplays = 2;

    private readonly string _secretPassword;
    private readonly ISoundPlayer? _soundService;
    private readonly Int32Rect? _boundsPx;
    private readonly bool _isBlackoutOnly;
    private readonly WinlockerBreachGame _breachGame = new();
    private readonly List<Button> _nodeButtons = new(WinlockerBreachGame.NodeCount);
    private CancellationTokenSource? _playbackCts;
    private bool _isPlayingSequence;
    private int _replaysRemaining = MaxReplays;
    private int _failedAttempts;
    private bool _allowClose;

    public WinlockerOverlayWindow(
        Rect boundsDip,
        string secretPassword,
        ISoundPlayer? soundService,
        Int32Rect? boundsPx = null,
        bool isBlackoutOnly = false)
    {
        InitializeComponent();

        _secretPassword = secretPassword;
        _soundService = soundService;
        _boundsPx = boundsPx;
        _isBlackoutOnly = isBlackoutOnly;

        Left = boundsDip.Left;
        Top = boundsDip.Top;
        Width = boundsDip.Width;
        Height = boundsDip.Height;

        if (_isBlackoutOnly)
        {
            CardRoot.Visibility = Visibility.Collapsed;
        }
        else
        {
            WeakPasswordHintRun.Text = _secretPassword;
            InitializeNodeGrid();
        }

        SourceInitialized += (_, _) =>
        {
            WindowClickThroughHelper.HideFromTaskSwitcher(this, preventActivation: _isBlackoutOnly);
            if (_boundsPx is { Width: > 0, Height: > 0 } px)
            {
                DisplayMonitorHelper.SetWindowBoundsPhysical(this, px);
            }
        };
        Loaded += WinlockerOverlayWindow_Loaded;
        Closed += (_, _) => CancelPlayback();
    }

    private void InitializeNodeGrid()
    {
        for (int i = 0; i < WinlockerBreachGame.NodeCount; i++)
        {
            var btn = new Button
            {
                Content = $"[{i + 1:00}]",
                Tag = i,
                Height = 42,
                Margin = new Thickness(4),
                Background = NodeIdleBg,
                Foreground = NodeIdleFg,
                BorderBrush = NodeIdleBorder,
                BorderThickness = new Thickness(1),
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
            System.Windows.Automation.AutomationProperties.SetName(btn, $"Узел матрицы {i + 1}");
            btn.Click += NodeButton_Click;
            _nodeButtons.Add(btn);
            NodeGrid.Children.Add(btn);
        }
    }

    public void ForceClose()
    {
        _allowClose = true;
        CancelPlayback();
        Close();
    }

    private void WinlockerOverlayWindow_Loaded(object sender, RoutedEventArgs e)
    {
        if (_isBlackoutOnly) return;

        WindowAnimationHelper.AttachAmbientGlitch(
            this,
            CardTranslate,
            CardRoot,
            maxShiftX: 4.5);
        _soundService?.Play(SoundEffect.GlitchBurst);
        FocusPasswordInput();
        _ = Dispatcher.BeginInvoke(FocusPasswordInput, System.Windows.Threading.DispatcherPriority.Input);
        _ = PlaySequenceAsync(initialDelayMs: 500);
    }

    private void FocusPasswordInput()
    {
        if (_isBlackoutOnly || !IsLoaded) return;
        if (!IsActive) Activate();
        FocusManager.SetFocusedElement(this, PasswordInputBox);
        PasswordInputBox.Focus();
        Keyboard.Focus(PasswordInputBox);
    }

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_isBlackoutOnly) return;
        if (!IsActive) Activate();
    }

    private void CancelPlayback()
    {
        _playbackCts?.Cancel();
        _playbackCts?.Dispose();
        _playbackCts = null;
    }

    private void ResetAllNodeVisuals()
    {
        foreach (Button btn in _nodeButtons)
        {
            btn.Background = NodeIdleBg;
            btn.Foreground = NodeIdleFg;
            btn.BorderBrush = NodeIdleBorder;
        }
    }

    private async Task FlashNodeAsync(int index, SolidColorBrush bg, int durationMs, CancellationToken token)
    {
        Button btn = _nodeButtons[index];
        btn.Background = bg;
        btn.Foreground = DarkTextFg;
        btn.BorderBrush = bg;
        await Task.Delay(durationMs, token);
        btn.Background = NodeIdleBg;
        btn.Foreground = NodeIdleFg;
        btn.BorderBrush = NodeIdleBorder;
    }

    private void SetInputLocked(bool locked)
    {
        _isPlayingSequence = locked;
        NodeGrid.IsHitTestVisible = !locked;
        NodeGrid.Cursor = locked ? Cursors.Wait : Cursors.Hand;
        ReplaySequenceButton.Content = $"[ПОВТОР ({_replaysRemaining})]";
        ReplaySequenceButton.IsEnabled = !locked && !_breachGame.IsCompleted && _replaysRemaining > 0;
    }

    private async Task PlaySequenceAsync(int initialDelayMs = 250)
    {
        CancelPlayback();
        var cts = new CancellationTokenSource();
        _playbackCts = cts;
        CancellationToken token = cts.Token;

        SetInputLocked(true);
        ResetAllNodeVisuals();
        BreachRoundText.Text = $"ЭТАП {_breachGame.CurrentRound}/{_breachGame.TotalRounds}";
        BreachStatusText.Text = "НАБЛЮДАЙ ЗА СИГНАЛОМ...";

        int roundOffset = _breachGame.CurrentRound - 1;
        int flashMs = Math.Max(180, 300 - (roundOffset * 38));
        int gapMs = Math.Max(75, 120 - (roundOffset * 14));

        try
        {
            await Task.Delay(initialDelayMs, token);
            foreach (int nodeIndex in _breachGame.CurrentSequence)
            {
                _soundService?.Play(SoundEffect.UiTick);
                await FlashNodeAsync(nodeIndex, NodeSignalBg, flashMs, token);
                await Task.Delay(gapMs, token);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }

        SetInputLocked(false);
        BreachStatusText.Text = $"ПОВТОРИ КОМБИНАЦИЮ (0/{_breachGame.CurrentSequence.Count})";
    }

    private void ReplaySequenceButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isPlayingSequence || _breachGame.IsCompleted || _replaysRemaining <= 0) return;
        _replaysRemaining--;
        _ = PlaySequenceAsync(initialDelayMs: 120);
    }

    private async void NodeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isPlayingSequence || !NodeGrid.IsHitTestVisible || _breachGame.IsCompleted) return;
        if (sender is not Button { Tag: int nodeIndex }) return;

        BreachStepResult result = _breachGame.SubmitNode(nodeIndex);
        switch (result)
        {
            case BreachStepResult.Hit:
                _soundService?.Play(SoundEffect.UiClick);
                BreachStatusText.Text = $"ПОВТОРИ КОМБИНАЦИЮ ({_breachGame.InputIndex}/{_breachGame.CurrentSequence.Count})";
                await FlashNodeAsync(nodeIndex, NodeHitBg, 160, CancellationToken.None);
                break;

            case BreachStepResult.RoundCleared:
                SetInputLocked(true);
                _soundService?.Play(SoundEffect.CmdOk);
                BreachStatusText.Text = $"ЭТАП {_breachGame.CurrentRound - 1} ПРОЙДЕН // СЛЕДУЮЩИЙ...";
                await FlashNodeAsync(nodeIndex, NodeHitBg, 220, CancellationToken.None);
                if (!_allowClose) _ = PlaySequenceAsync(initialDelayMs: 320);
                break;

            case BreachStepResult.GameWon:
                SetInputLocked(true);
                _soundService?.Play(SoundEffect.CmdOk);
                BreachStatusText.Text = "[ACCESS_GRANTED] МАТРИЦА ВЗЛОМАНА!";
                ErrorStatusText.Text = "СИСТЕМА РАЗБЛОКИРОВАНА // ЛАДНО, ТЫ ПОБЕДИЛ~";
                await FlashNodeAsync(nodeIndex, NodeHitBg, 320, CancellationToken.None);
                if (!_allowClose) ForceClose();
                break;

            case BreachStepResult.Miss:
                SetInputLocked(true);
                _failedAttempts++;
                AttemptCounterText.Text = $"ATTEMPTS: {_failedAttempts}";
                ErrorStatusText.Text = "[NODE_MISMATCH] МИМО! СБРОС НА ЭТАП 1~";
                BreachStatusText.Text = "ОШИБКА ПОСЛЕДОВАТЕЛЬНОСТИ!";
                _soundService?.Play(SoundEffect.CmdError);
                await FlashNodeAsync(nodeIndex, NodeMissBg, 280, CancellationToken.None);
                if (!_allowClose) _ = PlaySequenceAsync(initialDelayMs: 350);
                break;
        }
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