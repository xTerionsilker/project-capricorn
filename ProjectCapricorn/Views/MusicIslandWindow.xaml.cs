using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class MusicIslandWindow : Window, IIslandLayoutParticipant
{
    private const double ChamferSize = 9.0;
    private const double RackWidth = 312.0;
    private const double CompactHeight = 48.0;
    private const double ExpandedHeight = 120.0;

    private readonly IMusicMediaService _musicService;
    private readonly ISoundPlayer? _sound;
    private readonly IslandHoverController _hoverController;
    private string? _lastCoverKey;
    private string? _lastMonitorDeviceName;
    private bool? _lastAppliedPlayingState;
    private string? _lastTitleText;
    private string? _lastArtistText;
    private bool _hasPositionedOnce;
    private TimeSpan _lastPosition;
    private TimeSpan _lastDuration;
    private bool _isPlaying;
    private bool _trackChangedPending;
    private bool _isExpanded;
    private bool _isHiding;

    public string LayoutKey => "music";

    public string? MonitorDeviceName
    {
        get => _lastMonitorDeviceName;
        set => _lastMonitorDeviceName = value;
    }

    public bool IsIslandVisible => IsVisible && !_isHiding;
    public double IslandWidth => ActualWidth > 0 ? ActualWidth : Width;
    public double IslandHeight => ActualHeight > 0 ? ActualHeight : Height;

    public double IslandLeft
    {
        set { BeginAnimation(LeftProperty, null); Left = value; }
    }

    public double IslandTop
    {
        set { BeginAnimation(TopProperty, null); Top = value; }
    }

    public event EventHandler? LayoutChanged;

    public MusicIslandWindow(IMusicMediaService musicService, ISoundPlayer? sound = null)
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => LayoutChanged?.Invoke(this, EventArgs.Empty);
        WindowAnimationHelper.AttachAmbientGlitch(this, GlitchShift, IslandContentClip, maxShiftX: 2.0);
        _musicService = musicService;
        _sound = sound;
        _hoverController = new IslandHoverController(() => SetExpandedMode(true), () => SetExpandedMode(false));
        _hoverController.AttachHoverTracking(this, IslandContentClip, ControlsPanel);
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

        string artist = string.IsNullOrWhiteSpace(track.Artist) ? "Spotify" : track.Artist;

        if (!string.Equals(_lastTitleText, track.Title, StringComparison.Ordinal) ||
            !string.Equals(_lastArtistText, artist, StringComparison.Ordinal))
        {
            if (!string.IsNullOrEmpty(_lastTitleText)) WindowAnimationHelper.TriggerGlitch(this);
            _trackChangedPending = true;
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
            if (_lastAppliedPlayingState.HasValue) WindowAnimationHelper.TriggerGlitch(this);
            _lastAppliedPlayingState = track.IsPlaying;
            var accentBrush = track.IsPlaying ? CapriPalette.NeonGreen : CapriPalette.HazardRed;
            StatusBadge.Text = track.IsPlaying ? "[▶ PLAYING]" : "[❚❚ PAUSED]";
            StatusBadge.Foreground = accentBrush;
            CompactStatusBadge.Text = track.IsPlaying ? "[▶]" : "[❚❚]";
            CompactStatusBadge.Foreground = accentBrush;
            ProgressFill.Background = accentBrush;
            CompactProgressFill.Background = accentBrush;
            TopLeftBracket.Stroke = accentBrush;
            BottomRightBracket.Stroke = accentBrush;
            SpineBar.Fill = accentBrush;
            PlayPauseBtn.Content = track.IsPlaying ? "⏸" : "▶";
        }

        UpdateCover(track);
        UpdateProgress(track.Position, track.Duration);
        if (!_hasPositionedOnce || monitorChanged)
        {
            _hasPositionedOnce = true;
            LayoutChanged?.Invoke(this, EventArgs.Empty);
        }

        if (!IsVisible || _isHiding)
        {
            _isHiding = false;
            if (!IsVisible) Show();
            LayoutChanged?.Invoke(this, EventArgs.Empty);
            WindowAnimationHelper.PlayIslandBoot(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale);
        }
    }

    public void HideIsland()
    {
        if (!IsVisible || _isHiding) return;
        _hoverController.CancelPendingCollapse();
        _isHiding = true;
        WindowAnimationHelper.PlayIslandShutdown(this, WindowTranslate, WindowScale, IslandContentClip, IslandFrame, SpineScale, () =>
        {
            if (_isHiding)
            {
                _isHiding = false;
                SetExpandedMode(false);
                Hide();
            }
        });
    }

    private void SetExpandedMode(bool expanded)
    {
        if (_isExpanded == expanded) return;
        _isExpanded = expanded;

        double targetHeight = expanded ? ExpandedHeight : CompactHeight;
        ExpandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        CompactPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;

        FrameworkElement activePanel = expanded ? ExpandedPanel : CompactPanel;
        if (!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(HeightProperty, null);
            activePanel.BeginAnimation(OpacityProperty, null);
            Height = targetHeight;
            activePanel.Opacity = 1.0;
            UpdateProgress(_lastPosition, _lastDuration);
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var hAnim = new DoubleAnimation(targetHeight, duration) { EasingFunction = ease };
        var fadeAnim = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };

        hAnim.Completed += (_, _) => UpdateProgress(_lastPosition, _lastDuration);

        BeginAnimation(HeightProperty, hAnim);
        activePanel.BeginAnimation(OpacityProperty, fadeAnim);
        UpdateProgress(_lastPosition, _lastDuration);
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e) => _hoverController.HandleHoverEnter();

    private void Window_MouseLeave(object sender, MouseEventArgs e) => _hoverController.HandleHoverLeave();

    private void UpdateCover(MusicTrackInfo track)
    {
        string coverKey = $"{track.Artist}|{track.Title}";
        if (string.Equals(_lastCoverKey, coverKey, StringComparison.Ordinal)) return;
        bool hadPreviousCover = _lastCoverKey != null;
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
                if (hadPreviousCover) PlayCoverTick();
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

    // Короткий провал прозрачности новой обложки: она «просачивается» сквозь глитч,
    // а не щёлкает в полный рост. Первая обложка тика не получает.
    private void PlayCoverTick()
    {
        if (WindowAnimationHelper.AreEffectsSuppressed) return;

        var dip = new DoubleAnimationUsingKeyFrames();
        dip.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        dip.KeyFrames.Add(new LinearDoubleKeyFrame(0.25, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        dip.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));

        bool finished = false;
        dip.Completed += (_, _) =>
        {
            if (finished) return;
            finished = true;
            foreach (var image in new[] { CoverImage, CompactCoverImage })
            {
                image.BeginAnimation(OpacityProperty, null);
                image.Opacity = 1.0;
            }
        };
        foreach (var image in new[] { CoverImage, CompactCoverImage })
        {
            image.BeginAnimation(OpacityProperty, dip);
        }
    }

    private void UpdateProgress(TimeSpan position, TimeSpan duration)
    {
        double ratio = CalculateProgressRatio(position, duration);
        double expandedTrackWidth = ProgressTrack.ActualWidth > 0 ? ProgressTrack.ActualWidth : 204.0;
        double compactTrackWidth = CompactProgressTrack.ActualWidth > 0 ? CompactProgressTrack.ActualWidth : RackWidth;
        double targetExpanded = expandedTrackWidth * ratio;
        double targetCompact = compactTrackWidth * ratio;

        // Играющий трек: ползунок свипится к новой позиции опроса (~1,6 с),
        // а не прыгает ступенями. Смена трека/пауза/подавление — мгновенно.
        bool animateSweep = _isPlaying && !_trackChangedPending && IsVisible
            && !WindowAnimationHelper.AreEffectsSuppressed;
        if (animateSweep)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var durationAnim = TimeSpan.FromMilliseconds(1600);
            ProgressFill.BeginAnimation(WidthProperty,
                new DoubleAnimation(targetExpanded, durationAnim) { EasingFunction = ease });
            CompactProgressFill.BeginAnimation(WidthProperty,
                new DoubleAnimation(targetCompact, durationAnim) { EasingFunction = ease });
        }
        else
        {
            ProgressFill.BeginAnimation(WidthProperty, null);
            CompactProgressFill.BeginAnimation(WidthProperty, null);
            ProgressFill.Width = targetExpanded;
            CompactProgressFill.Width = targetCompact;
        }
        _trackChangedPending = false;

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
        _musicService.PreviousTrack();
    }

    private void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        if (_isPlaying) _musicService.Pause();
        else _musicService.Play();
    }

    private void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        _sound?.Play(SoundEffect.UiClick);
        _musicService.NextTrack();
    }

    private void IslandContainer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double w = e.NewSize.Width;
        double h = e.NewSize.Height;
        if (w <= 0 || h <= 0) return;

        HudGeometryHelper.ApplyIslandChrome(IslandFrame, IslandContentClip, TopLeftBracket, BottomRightBracket, w, h, ChamferSize);
        LayoutChanged?.Invoke(this, EventArgs.Empty);
    }
}
