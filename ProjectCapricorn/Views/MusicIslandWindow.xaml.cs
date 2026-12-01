using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class MusicIslandWindow : Window
{
    private const double ChamferSize = 9.0;
    private const double TopMarginDip = 8.0;
    private const double CompactWidth = 280.0;
    private const double CompactHeight = 40.0;
    private const double ExpandedWidth = 410.0;
    private const double ExpandedHeight = 84.0;

    private static readonly SolidColorBrush PlayingAccentBrush = CreateFrozenBrush(0x0f, 0xff, 0x55);
    private static readonly SolidColorBrush PausedAccentBrush = CreateFrozenBrush(0xfe, 0x09, 0x2b);

    private readonly IMusicMediaService _spotifyService;
    private readonly ISoundPlayer? _sound;
    private readonly DispatcherTimer _hoverCollapseTimer;
    private string? _lastCoverKey;
    private string? _lastMonitorDeviceName;
    private bool? _lastAppliedPlayingState;
    private string? _lastTitleText;
    private string? _lastArtistText;
    private bool _hasPositionedOnce;
    private TimeSpan _lastPosition;
    private TimeSpan _lastDuration;
    private bool _isPlaying;
    private bool _isExpanded;
    private bool _isModeAnimating;
    private bool _isHiding;

    public MusicIslandWindow(IMusicMediaService spotifyService, ISoundPlayer? sound = null)
    {
        InitializeComponent();
        WindowAnimationHelper.AttachAmbientGlitch(this, WindowTranslate, IslandContentClip, maxShiftX: 2.0);
        _spotifyService = spotifyService;
        _sound = sound;
        _hoverCollapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        _hoverCollapseTimer.Tick += (_, _) =>
        {
            _hoverCollapseTimer.Stop();
            SetExpandedMode(false);
        };
        WindowClickThroughHelper.AttachHoverTracking(
            this,
            () =>
            {
                _hoverCollapseTimer.Stop();
                SetExpandedMode(true);
            },
            () =>
            {
                _hoverCollapseTimer.Stop();
                _hoverCollapseTimer.Start();
            },
            ControlsPanel);
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
        WindowClickThroughHelper.EnableClickThrough(this);
    }

    public void UpdateTrack(MusicTrackInfo? track, string? monitorDeviceName)
    {
        bool monitorChanged = !string.Equals(_lastMonitorDeviceName, monitorDeviceName, StringComparison.OrdinalIgnoreCase);
        _lastMonitorDeviceName = monitorDeviceName;
        if (track == null || string.IsNullOrWhiteSpace(track.Title))
        {
            HideIsland();
            return;
        }

        _isPlaying = track.IsPlaying;
        _lastPosition = track.Position;
        _lastDuration = track.Duration;

        string fallbackArtist = _spotifyService.Provider == Models.MusicProvider.YouTubeMusic
            ? "YouTube Music"
            : "Spotify";
        string artist = string.IsNullOrWhiteSpace(track.Artist) ? fallbackArtist : track.Artist;

        if (!string.Equals(_lastTitleText, track.Title, StringComparison.Ordinal) ||
            !string.Equals(_lastArtistText, artist, StringComparison.Ordinal))
        {
            _lastTitleText = track.Title;
            _lastArtistText = artist;
            TitleText.Text = track.Title;
            ArtistText.Text = artist;
            CompactTitleText.Text = string.IsNullOrWhiteSpace(track.Artist)
                ? track.Title
                : $"{track.Title} — {track.Artist}";
        }

        if (_lastAppliedPlayingState != track.IsPlaying)
        {
            _lastAppliedPlayingState = track.IsPlaying;
            var accentBrush = track.IsPlaying ? PlayingAccentBrush : PausedAccentBrush;
            StatusBadge.Text = track.IsPlaying ? "[▶ PLAYING]" : "[❚❚ PAUSED]";
            StatusBadge.Foreground = accentBrush;
            CompactStatusBadge.Text = track.IsPlaying ? "[▶]" : "[❚❚]";
            CompactStatusBadge.Foreground = accentBrush;
            ProgressFill.Background = accentBrush;
            CompactProgressFill.Background = accentBrush;
            TopLeftBracket.Stroke = accentBrush;
            BottomRightBracket.Stroke = accentBrush;
            PlayPauseBtn.Content = track.IsPlaying ? "⏸" : "▶";
        }

        UpdateCover(track);
        UpdateProgress(track.Position, track.Duration);
        if (!_hasPositionedOnce || monitorChanged)
        {
            _hasPositionedOnce = true;
            UpdatePosition(monitorDeviceName);
        }

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            UpdatePosition(monitorDeviceName);
            WindowAnimationHelper.PlayGlitchOpen(this, WindowTranslate, WindowScale, sound: null);
        }
    }

    public void HideIsland()
    {
        if (!IsVisible || _isHiding) return;
        _hoverCollapseTimer.Stop();
        _isHiding = true;
        WindowAnimationHelper.PlayGlitchClose(this, WindowTranslate, WindowScale, sound: null, () =>
        {
            if (_isHiding)
            {
                _isHiding = false;
                SetExpandedMode(false);
                Hide();
            }
        });
    }

    public void UpdatePosition(string? monitorDeviceName)
    {
        _lastMonitorDeviceName = monitorDeviceName;
        if (_isModeAnimating) return;

        var work = DisplayMonitorHelper.ResolveMonitor(monitorDeviceName).WorkAreaDip;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        BeginAnimation(LeftProperty, null);
        Left = work.Left + Math.Max(0, (work.Width - width) / 2.0);
        Top = work.Top + TopMarginDip;
    }

    private void SetExpandedMode(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;

        double targetWidth = expanded ? ExpandedWidth : CompactWidth;
        double targetHeight = expanded ? ExpandedHeight : CompactHeight;
        var work = DisplayMonitorHelper.ResolveMonitor(_lastMonitorDeviceName).WorkAreaDip;
        double targetLeft = work.Left + Math.Max(0, (work.Width - targetWidth) / 2.0);
        Top = work.Top + TopMarginDip;

        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

        var activePanel = expanded ? ExpandedPanel : CompactPanel;
        if (!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(WidthProperty, null);
            BeginAnimation(HeightProperty, null);
            BeginAnimation(LeftProperty, null);
            activePanel.BeginAnimation(OpacityProperty, null);
            Width = targetWidth;
            Height = targetHeight;
            Left = targetLeft;
            activePanel.Opacity = 1.0;
            UpdateProgress(_lastPosition, _lastDuration);
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var wAnim = new DoubleAnimation(targetWidth, duration) { EasingFunction = ease };
        var hAnim = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var lAnim = new DoubleAnimation(targetLeft, duration) { EasingFunction = ease };
        var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };

        _isModeAnimating = true;
        wAnim.Completed += (_, _) =>
        {
            _isModeAnimating = false;
            UpdateProgress(_lastPosition, _lastDuration);
        };

        BeginAnimation(WidthProperty, wAnim);
        BeginAnimation(HeightProperty, hAnim);
        BeginAnimation(LeftProperty, lAnim);
        activePanel.BeginAnimation(OpacityProperty, fadeAnim);
        UpdateProgress(_lastPosition, _lastDuration);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _hoverCollapseTimer.Stop();
        SetExpandedMode(true);
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        _hoverCollapseTimer.Stop();
        _hoverCollapseTimer.Start();
    }

    private void UpdateCover(MusicTrackInfo track)
    {
        string coverKey = $"{track.Artist}|{track.Title}";
        if (string.Equals(_lastCoverKey, coverKey, StringComparison.Ordinal)) return;
        _lastCoverKey = coverKey;

        if (track.ThumbnailBytes is { Length: > 0 })
        {
            try
            {
                using var ms = new MemoryStream(track.ThumbnailBytes);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();

                CoverImage.Source = bmp;
                CompactCoverImage.Source = bmp;
                CoverImage.Visibility = Visibility.Visible;
                CompactCoverImage.Visibility = Visibility.Visible;
                CoverPlaceholder.Visibility = Visibility.Collapsed;
                CompactCoverPlaceholder.Visibility = Visibility.Collapsed;
                return;
            }
            catch
            {
                // Fallback на заглушку
            }
        }

        CoverImage.Source = null;
        CompactCoverImage.Source = null;
        CoverImage.Visibility = Visibility.Collapsed;
        CompactCoverImage.Visibility = Visibility.Collapsed;
        CoverPlaceholder.Visibility = Visibility.Visible;
        CompactCoverPlaceholder.Visibility = Visibility.Visible;
    }

    private void UpdateProgress(TimeSpan position, TimeSpan duration)
    {
        double ratio = CalculateProgressRatio(position, duration);
        double expandedTrackWidth = ProgressTrack.ActualWidth > 0 ? ProgressTrack.ActualWidth : 204.0;
        double compactTrackWidth = CompactProgressTrack.ActualWidth > 0 ? CompactProgressTrack.ActualWidth : CompactWidth;
        ProgressFill.Width = expandedTrackWidth * ratio;
        CompactProgressFill.Width = compactTrackWidth * ratio;

        if (duration > TimeSpan.Zero)
        {
            TimeText.Text = $"{FormatDuration(position)} / {FormatDuration(duration)}";
            CompactTimeText.Text = FormatDuration(position);
        }
        else
        {
            TimeText.Text = "--:-- / --:--";
            CompactTimeText.Text = "--:--";
        }
    }

    public static double CalculateProgressRatio(TimeSpan position, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return 0.0;
        double ratio = position.TotalMilliseconds / duration.TotalMilliseconds;
        return Math.Clamp(ratio, 0.0, 1.0);
    }

    public static string FormatDuration(TimeSpan time)
    {
        if (time < TimeSpan.Zero) time = TimeSpan.Zero;
        return time.TotalHours >= 1.0
            ? $"{(int)time.TotalHours:D2}:{time.Minutes:D2}:{time.Seconds:D2}"
            : $"{time.Minutes:D2}:{time.Seconds:D2}";
    }

    private void PrevBtn_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _spotifyService.PreviousTrack();
    }

    private void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_isPlaying) _spotifyService.Pause();
        else _spotifyService.Play();
    }

    private void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _spotifyService.NextTrack();
    }

    private void IslandContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width;
        double h = e.NewSize.Height;
        if (w <= 0 || h <= 0) return;

        double c = Math.Min(ChamferSize, Math.Min(w, h) / 2.0);
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(c, 0), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(w, 0), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w, h - c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w - c, h), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, h), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, c), isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();

        IslandFrame.Data = geometry;
        IslandContentClip.Clip = geometry;

        double leg = 10.0;
        var tl = new StreamGeometry();
        using (var ctx = tl.Open())
        {
            ctx.BeginFigure(new Point(0, c + leg), isFilled: false, isClosed: false);
            ctx.LineTo(new Point(0, c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(c, 0), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(c + leg, 0), isStroked: true, isSmoothJoin: false);
        }
        tl.Freeze();
        TopLeftBracket.Data = tl;

        var br = new StreamGeometry();
        using (var ctx = br.Open())
        {
            ctx.BeginFigure(new Point(w - c - leg, h), isFilled: false, isClosed: false);
            ctx.LineTo(new Point(w - c, h), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w, h - c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(w, h - c - leg), isStroked: true, isSmoothJoin: false);
        }
        br.Freeze();
        BottomRightBracket.Data = br;

        UpdatePosition(_lastMonitorDeviceName);
    }
}
