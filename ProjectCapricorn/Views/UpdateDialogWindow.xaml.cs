using System;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Navigation;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class UpdateDialogWindow : Window, IDisposable
{
    private readonly UpdateInfo _updateInfo;
    private readonly IUpdateService _updateService;
    private readonly ISoundPlayer? _sound;
    private readonly IExternalUrlOpenerService _urlOpener;
    private readonly Action<string> _onSkipVersion;
    private readonly Action? _beforeShutdown;
    private CancellationTokenSource? _downloadCts;
    private bool _isDownloading;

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

        VersionSummaryText.Text = $"[{App.AppVersion}]  ->  [{updateInfo.TagName}]";
        double sizeMb = updateInfo.FileSizeBytes > 0 ? updateInfo.FileSizeBytes / (1024.0 * 1024.0) : 0;
        SizeText.Text = sizeMb > 0 ? $"Пакет: {updateInfo.AssetName} ({sizeMb:F1} МБ)" : $"Пакет: {updateInfo.AssetName}";
        ReleaseNotesViewer.Document = MarkdownFlowDocumentRenderer.Render(updateInfo.ReleaseNotes);

        WindowAnimationHelper.AttachGlitchAnimations(this, WindowTranslate, WindowScale, _sound);
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, RootContentGrid);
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
        StatusText.Text = "Загрузка обновления…";
        DownloadProgressBar.Value = 0;

        _downloadCts = new CancellationTokenSource();
        var progress = new Progress<double>(p =>
        {
            double percent = p * 100.0;
            DownloadProgressBar.Value = percent;
            StatusText.Text = $"Загрузка обновления… {percent:F0}%";
        });

        try
        {
            string zipPath = await _updateService.DownloadUpdateAsync(_updateInfo, progress, _downloadCts.Token);
            StatusText.Text = "Распаковка и перезапуск…";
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
        _isDownloading = false;
        _downloadCts?.Dispose();
        _downloadCts = null;
        UpdateBtn.IsEnabled = true;
        SkipBtn.IsEnabled = true;
        LaterBtn.Content = "[ПОЗЖЕ]";
        StatusText.Text = message;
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

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        Dispose();
    }

    public void Dispose()
    {
        _downloadCts?.Cancel();
        _downloadCts?.Dispose();
        _downloadCts = null;
        GC.SuppressFinalize(this);
    }
}
