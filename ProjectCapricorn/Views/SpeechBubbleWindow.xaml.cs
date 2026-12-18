using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class SpeechBubbleWindow : Window, ISpeechBubbleView
{
    private const double ChamferSize = 10.0;
    private const int RevealTickMs = 30;
    private const string GlitchGlyphs = "█▓▒░#%<>/\\|+*~_=:.";
    private readonly DispatcherTimer _autoHideTimer;
    private readonly DispatcherTimer _revealTimer;
    private bool _isHiding;
    private string _fullMessage = string.Empty;
    private int _revealedChars;
    private int _charsPerTick = 1;
    private int _stallTicks;

    public event Action? Hidden;

    public SpeechBubbleWindow()
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, BubbleContentClip, maxShiftX: 2.0);
        _revealTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RevealTickMs) };
        _revealTimer.Tick += RevealTimer_Tick;

        _autoHideTimer = new DispatcherTimer();
        _autoHideTimer.Tick += (_, _) =>
        {
            _autoHideTimer.Stop();
            StopReveal();
            _isHiding = true;
            WindowAnimationHelper.PlaySeamClose(this, WindowTranslate, WindowScale, sound: null, compact: true, onComplete: () =>
            {
                if (_isHiding)
                {
                    _isHiding = false;
                    Hide();
                    Hidden?.Invoke();
                }
            });
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
    }

    public void ShowText(string message, string? header = null, string? status = null, int displaySeconds = 4)
    {
        if (!string.IsNullOrEmpty(header)) HeaderTag.Text = header;
        if (!string.IsNullOrEmpty(status)) StatusTag.Text = status;

        // Декод реплики: текст материализуется слева направо сквозь глитч-статику,
        // как сама Капри — через шов. Замены один-в-один и пробелы на месте, поэтому
        // моноширинное облачко сразу имеет финальный размер и не прыгает при выводе.
        _fullMessage = message ?? string.Empty;
        bool animateReveal = _fullMessage.Length > 1 && !WindowAnimationHelper.AreEffectsSuppressed;
        TimeSpan revealDuration = TimeSpan.Zero;
        if (animateReveal)
        {
            double durationMs = Math.Clamp(180.0 + _fullMessage.Length * 4.0, 280.0, 850.0);
            int totalTicks = Math.Max(1, (int)Math.Round(durationMs / RevealTickMs));
            _charsPerTick = Math.Max(1, (int)Math.Ceiling(_fullMessage.Length / (double)totalTicks));
            _revealedChars = 0;
            _stallTicks = 0;
            revealDuration = TimeSpan.FromMilliseconds(durationMs);
            AutomationProperties.SetLiveSetting(MessageText, AutomationLiveSetting.Off);
            MessageText.Text = BuildRevealFrame();
            _revealTimer.Start();
        }
        else
        {
            _revealTimer.Stop();
            _stallTicks = 0;
            AutomationProperties.SetLiveSetting(MessageText, AutomationLiveSetting.Polite);
            MessageText.Text = _fullMessage;
        }

        _autoHideTimer.Stop();
        _autoHideTimer.Interval =
            TimeSpan.FromSeconds(Math.Max(2, displaySeconds)) + revealDuration;
        _autoHideTimer.Start();

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            WindowAnimationHelper.PlaySeamOpen(this, WindowTranslate, WindowScale, sound: null, compact: true);
        }
    }

    // Паузы-биты на пунктуации: Капри «договаривает» фразу, а статика хвоста
    // продолжает мерцать — ритм её чирпов вместо ровного печатания машинки.
    private void RevealTimer_Tick(object? sender, EventArgs e)
    {
        if (_stallTicks > 0)
        {
            _stallTicks--;
            MessageText.Text = BuildRevealFrame();
            return;
        }

        int from = _revealedChars;
        _revealedChars = Math.Min(_fullMessage.Length, _revealedChars + _charsPerTick);
        if (_revealedChars >= _fullMessage.Length)
        {
            CompleteReveal();
            return;
        }

        for (int i = _revealedChars - 1; i >= from; i--)
        {
            char c = _fullMessage[i];
            if (c is ' ' or '\t') continue;
            _stallTicks = c switch
            {
                '.' or '!' or '?' or '…' or '\n' => 2,
                ',' or ';' or ':' or '—' => 1,
                _ => 0,
            };
            break;
        }

        MessageText.Text = BuildRevealFrame();
    }

    private string BuildRevealFrame()
    {
        var frame = new StringBuilder(_fullMessage.Length);
        for (int i = 0; i < _fullMessage.Length; i++)
        {
            char c = _fullMessage[i];
            if (i < _revealedChars || char.IsWhiteSpace(c))
            {
                frame.Append(c);
            }
            else if (i == _revealedChars)
            {
                frame.Append('█');
            }
            else if (char.IsSurrogate(c))
            {
                frame.Append(c);
            }
            else
            {
                frame.Append(GlitchGlyphs[Random.Shared.Next(GlitchGlyphs.Length)]);
            }
        }

        return frame.ToString();
    }

    private void CompleteReveal()
    {
        _revealTimer.Stop();
        _stallTicks = 0;
        MessageText.Text = _fullMessage;
        AutomationProperties.SetLiveSetting(MessageText, AutomationLiveSetting.Polite);
    }

    private void StopReveal()
    {
        if (!_revealTimer.IsEnabled) return;
        _revealTimer.Stop();
        _stallTicks = 0;
        MessageText.Text = _fullMessage;
        AutomationProperties.SetLiveSetting(MessageText, AutomationLiveSetting.Polite);
    }

    protected override void OnClosed(EventArgs e)
    {
        _revealTimer.Stop();
        _autoHideTimer.Stop();
        base.OnClosed(e);
    }

    public void UpdatePosition(double petLeft, double petTop, double petWidth, double petHeight)
    {
        UpdateLayout();
        Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bubbleWidth = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
        double bubbleHeight = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

        double targetLeft = petLeft + (petWidth / 2.0) - (bubbleWidth / 2.0);
        double targetTop = petTop - bubbleHeight + 8;

        var workArea = SystemParameters.WorkArea;
        if (targetTop < workArea.Top)
        {
            targetTop = petTop + petHeight - 8;
        }

        targetLeft = Math.Clamp(targetLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - bubbleWidth));
        targetTop = Math.Clamp(targetTop, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - bubbleHeight));

        Left = targetLeft;
        Top = targetTop;
    }

    private void BubbleContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
        HudGeometryHelper.ApplyChamfer(BubbleFrame, BubbleContentClip, e.NewSize.Width, e.NewSize.Height, ChamferSize);
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopReveal();
        _autoHideTimer.Stop();
        _isHiding = false;
        Hide();
        Hidden?.Invoke();
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _autoHideTimer.Stop();
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (IsVisible && !_isHiding) _autoHideTimer.Start();
    }
}
