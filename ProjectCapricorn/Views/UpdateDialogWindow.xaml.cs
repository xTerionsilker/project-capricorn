using System;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Windows.Threading;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class UpdateDialogWindow : Window, IDisposable
{
    private const string GlitchGlyphs = "█▓▒░#%<>/\\|+*~_=:.";
    private const int StatusDecodeTickMs = 30;
    private readonly UpdateInfo _updateInfo;
    private readonly IUpdateService _updateService;
    private readonly ISoundPlayer? _sound;
    private readonly IExternalUrlOpenerService _urlOpener;
    private readonly Action<string> _onSkipVersion;
    private readonly Action? _beforeShutdown;
    private readonly DispatcherTimer _statusDecodeTimer;
    private CancellationTokenSource? _downloadCts;
    private bool _isDownloading;
    private string _fullStatus = string.Empty;
    private int _statusRevealed;
    private int _statusCharsPerTick = 1;

    public UpdateDialogWindow(
        UpdateInfo updateInfo,
        IUpdateService updateService,
        Action<string> onSkipVersion,
        Action? beforeShutdown = null,
        ISoundPlayer? sound = null,
        IExternalUrlOpenerService? urlOpener = null)
    {
        ArgumentNullException.ThrowIfNull(urlOpener);
        InitializeComponent();
        _updateInfo = updateInfo;
        _updateService = updateService;
        _onSkipVersion = onSkipVersion;
        _beforeShutdown = beforeShutdown;
        _sound = sound;
        _urlOpener = urlOpener;
        ReleaseNotesViewer.AddHandler(
            Hyperlink.RequestNavigateEvent,
            new RequestNavigateEventHandler(OnReleaseNotesNavigate));

        _statusDecodeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _statusDecodeTimer.Tick += StatusDecodeTimer_Tick;

        VersionSummaryText.Text = $"[{App.AppVersion}]  ->  [{updateInfo.TagName}]";
        double sizeMb = updateInfo.FileSizeBytes > 0 ? updateInfo.FileSizeBytes / (1024.0 * 1024.0) : 0;
        SizeText.Text = sizeMb > 0 ? $"Пакет: {updateInfo.AssetName} ({sizeMb:F1} МБ)" : $"Пакет: {updateInfo.AssetName}";
        ReleaseNotesViewer.Document = MarkdownFlowDocumentRenderer.Render(updateInfo.ReleaseNotes);

        Closing += (_, _) => _downloadCts?.Cancel();
        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, RootContentGrid);
    }

    private void OnReleaseNotesNavigate(object sender, RequestNavigateEventArgs e)
    {
        if (e.Uri.Scheme != Uri.UriSchemeHttp && e.Uri.Scheme != Uri.UriSchemeHttps) return;
        _urlOpener.Open(e.Uri.AbsoluteUri);
        e.Handled = true;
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
            LaterButton_Click(this, new RoutedEventArgs());
        }
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDownloading) return;
        _isDownloading = true;
        _sound?.Play(SoundEffect.UiClick);

        UpdateBtn.IsEnabled = false;
        SkipBtn.IsEnabled = false;
        LaterBtn.Content = "[ОТМЕНА]";
        ProgressPanel.Visibility = Visibility.Visible;
        SetStatus("Загрузка обновления…", decode: true);
        DownloadProgressBar.Value = 0;

        _downloadCts = new CancellationTokenSource();
        var token = _downloadCts.Token;
        bool staging = false;
        var progress = new Progress<double>(p =>
        {
            if (staging || token.IsCancellationRequested) return;
            double percent = p * 100.0;
            DownloadProgressBar.Value = percent;
            SetStatus($"Загрузка обновления… {percent:F0}%", decode: false);
        });

        try
        {
            string zipPath = await _updateService.DownloadUpdateAsync(_updateInfo, progress, token);
            staging = true;
            token.ThrowIfCancellationRequested();
            SetStatus("Распаковка и перезапуск…", decode: true);
            await _updateService.PrepareUpdateAsync(zipPath, token);
            token.ThrowIfCancellationRequested();
            _updateService.ApplyUpdateAndRestart(zipPath, _beforeShutdown, () => Application.Current.Shutdown());
        }
        catch (OperationCanceledException)
        {
            ResetAfterDownloadFailure("Загрузка отменена.");
        }
        catch (Exception ex)
        {
            ResetAfterDownloadFailure($"Ошибка: {ex.Message}");
        }
    }

    private void ResetAfterDownloadFailure(string message)
    {
        if (!IsLoaded) return;
        _isDownloading = false;
        _downloadCts?.Dispose();
        _downloadCts = null;
        UpdateBtn.IsEnabled = true;
        SkipBtn.IsEnabled = true;
        LaterBtn.Content = "[ПОЗЖЕ]";
        SetStatus(message, decode: true);
        StatusText.Foreground = ProjectCapricorn.Constants.CapriPalette.HazardRed;
    }

    private void LaterButton_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_isDownloading)
        {
            _downloadCts?.Cancel();
            return;
        }
        Close();
    }

    private void SkipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isDownloading) return;
        _sound?.Play(SoundEffect.UiClick);
        _onSkipVersion(_updateInfo.Version);
        Close();
    }

    // Фазовые сообщения декодируются глитч-статикой (тот же приём, что облачко);
    // промежуточные проценты идут напрямую — декод на каждый апдейт был бы кашей.
    private void SetStatus(string text, bool decode)
    {
        _fullStatus = text ?? string.Empty;
        if (!decode || _fullStatus.Length <= 1 || WindowAnimationHelper.AreEffectsSuppressed)
        {
            _statusDecodeTimer.Stop();
            AutomationProperties.SetLiveSetting(StatusText, AutomationLiveSetting.Polite);
            StatusText.Text = _fullStatus;
            return;
        }

        double durationMs = Math.Clamp(180.0 + _fullStatus.Length * 4.0, 280.0, 850.0);
        int totalTicks = Math.Max(1, (int)Math.Round(durationMs / StatusDecodeTickMs));
        _statusCharsPerTick = Math.Max(1, (int)Math.Ceiling(_fullStatus.Length / (double)totalTicks));
        _statusRevealed = 0;
        AutomationProperties.SetLiveSetting(StatusText, AutomationLiveSetting.Off);
        StatusText.Text = BuildStatusFrame();
        _statusDecodeTimer.Start();
    }

    private void StatusDecodeTimer_Tick(object? sender, EventArgs e)
    {
        _statusRevealed = Math.Min(_fullStatus.Length, _statusRevealed + _statusCharsPerTick);
        if (_statusRevealed >= _fullStatus.Length)
        {
            _statusDecodeTimer.Stop();
            AutomationProperties.SetLiveSetting(StatusText, AutomationLiveSetting.Polite);
            StatusText.Text = _fullStatus;
            return;
        }

        StatusText.Text = BuildStatusFrame();
    }

    private string BuildStatusFrame()
    {
        var frame = new StringBuilder(_fullStatus.Length);
        for (int i = 0; i < _fullStatus.Length; i++)
        {
            char c = _fullStatus[i];
            if (i < _statusRevealed || char.IsWhiteSpace(c))
            {
                frame.Append(c);
            }
            else if (i == _statusRevealed)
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

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Dispose();
    }

    public void Dispose()
    {
        _statusDecodeTimer.Stop();
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        GC.SuppressFinalize(this);
    }
}
