using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using ProjectCapricorn.Models;
using Windows.Media.Control;

namespace ProjectCapricorn.Services;

public sealed record MusicTrackInfo(
    string Artist,
    string Title,
    bool IsPlaying,
    TimeSpan Position,
    TimeSpan Duration,
    byte[]? ThumbnailBytes = null);

public interface IMusicMediaService
{
    // Срабатывает, когда SMTC сообщает об изменении сессии/трека/воспроизведения:
    // координатор перечитывает состояние сразу, а не на следующем опросе.
    event Action? TrackChanged;
    MusicProvider Provider { get; set; }
    void Play();
    void Pause();
    void NextTrack();
    void PreviousTrack();
    bool SearchAndPlay(string query);
    Task<MusicTrackInfo?> GetCurrentTrackAsync();
}

public class MusicMediaService : IMusicMediaService
{
    private sealed record CachedThumbnail(string Key, byte[]? Bytes);

    private readonly Action<string>? _openUri;
    private readonly Action<int, byte> _sendCommand;
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private GlobalSystemMediaTransportControlsSession? _watchedSession;
    private bool _managerEventsWired;
    private volatile CachedThumbnail? _cachedThumbnail;

    public event Action? TrackChanged;

    public MusicProvider Provider { get; set; } = MusicProvider.Spotify;

    public MusicMediaService(Action<string>? openUri = null, Action<int, byte>? sendCommand = null)
    {
        _openUri = openUri;
        _sendCommand = sendCommand ?? SendSpotifyCommand;
    }
    private const int WmAppCommand = 0x0319;
    private const int AppCommandMediaNextTrack = 11;
    private const int AppCommandMediaPreviousTrack = 12;
    private const int AppCommandMediaStop = 13;
    private const int AppCommandMediaPlayPause = 14;

    private const byte VkMediaNextTrack = 0xB0;
    private const byte VkMediaPrevTrack = 0xB1;
    private const byte VkMediaPlayPause = 0xB3;
    private const int KeyEventFKeyUp = 0x0002;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public bool IsSpotifyRunning()
    {
        var processes = Process.GetProcessesByName("Spotify");
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var proc in processes) proc.Dispose();
        }
    }

    private static IntPtr GetSpotifyMainWindowHandle()
    {
        var processes = Process.GetProcessesByName("Spotify");
        try
        {
            IntPtr fallback = IntPtr.Zero;
            foreach (var proc in processes)
            {
                IntPtr hwnd = proc.MainWindowHandle;
                if (hwnd == IntPtr.Zero) continue;
                if (!string.IsNullOrWhiteSpace(proc.MainWindowTitle))
                {
                    return hwnd;
                }
                if (fallback == IntPtr.Zero) fallback = hwnd;
            }
            return fallback;
        }
        finally
        {
            foreach (var proc in processes) proc.Dispose();
        }
    }

    private void SendSpotifyCommand(int appCommand, byte fallbackVk)
    {
        IntPtr hwnd = GetSpotifyMainWindowHandle();
        if (hwnd != IntPtr.Zero)
        {
            SendMessage(hwnd, WmAppCommand, IntPtr.Zero, (IntPtr)(appCommand << 16));
            return;
        }

        SendMediaKey(fallbackVk);
    }

    private static void SendMediaKey(byte fallbackVk)
    {
        keybd_event(fallbackVk, 0, 0, UIntPtr.Zero);
        keybd_event(fallbackVk, 0, KeyEventFKeyUp, UIntPtr.Zero);
    }

    public static bool IsSessionForProvider(string? sourceAppUserModelId, MusicProvider provider)
    {
        if (string.IsNullOrWhiteSpace(sourceAppUserModelId))
        {
            return false;
        }

        if (provider != MusicProvider.Spotify)
        {
            return false;
        }

        return sourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase);
    }

    public static string BuildSearchUri(MusicProvider provider, string query)
    {
        string encoded = Uri.EscapeDataString(query.Trim());
        return $"spotify:search:{encoded}";
    }

    private async Task<GlobalSystemMediaTransportControlsSession?> GetProviderSessionAsync()
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                _sessionManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                WireManagerEvents();
                var provider = Provider;
                GlobalSystemMediaTransportControlsSession? firstMatch = null;

                foreach (var session in _sessionManager.GetSessions())
                {
                    if (!IsSessionForProvider(session.SourceAppUserModelId, provider))
                    {
                        continue;
                    }

                    if (session.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    {
                        WatchSession(session);
                        return session;
                    }

                    firstMatch ??= session;
                }

                WatchSession(firstMatch);
                return firstMatch;
            }
            catch (COMException) when (attempt == 0)
            {
                UnwireAllSessionEvents();
                _sessionManager = null;
            }
        }

        return null;
    }

    // Событийная модель SMTC: опрос координатора остаётся только fallback'ом для прогресса
    // воспроизведения, а смену трека/паузы/сессии WinRT сообщает сам — без опроса вхолостую.
    private void WireManagerEvents()
    {
        if (_managerEventsWired || _sessionManager == null) return;
        _sessionManager.SessionsChanged += OnSessionsChanged;
        _managerEventsWired = true;
    }

    private void WatchSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (session == null)
        {
            UnwatchSession();
            return;
        }

        // GetSessions() на каждый опрос создаёт новые RCW-обёртки той же сессии;
        // сравниваем по SourceAppUserModelId, чтобы не переподписываться вхолостую.
        if (_watchedSession != null
            && string.Equals(_watchedSession.SourceAppUserModelId, session.SourceAppUserModelId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        UnwatchSession();
        _watchedSession = session;
        _watchedSession.PlaybackInfoChanged += OnSessionPlaybackInfoChanged;
        _watchedSession.MediaPropertiesChanged += OnSessionMediaPropertiesChanged;
    }

    private void UnwatchSession()
    {
        if (_watchedSession == null) return;
        _watchedSession.PlaybackInfoChanged -= OnSessionPlaybackInfoChanged;
        _watchedSession.MediaPropertiesChanged -= OnSessionMediaPropertiesChanged;
        _watchedSession = null;
    }

    private void UnwireAllSessionEvents()
    {
        UnwatchSession();
        if (_managerEventsWired && _sessionManager != null)
        {
            _sessionManager.SessionsChanged -= OnSessionsChanged;
        }
        _managerEventsWired = false;
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        // Состав сессий изменился: watched-сессия могла умереть, следующий опрос переподпишется.
        UnwatchSession();
        RaiseTrackChanged();
    }

    private void OnSessionPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender,
        object args) =>
        RaiseTrackChanged();

    private void OnSessionMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        object args) =>
        RaiseTrackChanged();

    private void RaiseTrackChanged()
    {
        try
        {
            TrackChanged?.Invoke();
        }
        catch
        {
            // Подписчик не должен ломать WinRT-колбэк.
        }
    }

    public void Play()
    {
        _sendCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void Pause()
    {
        _sendCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void NextTrack()
    {
        _sendCommand(AppCommandMediaNextTrack, VkMediaNextTrack);
    }

    public void PreviousTrack()
    {
        _sendCommand(AppCommandMediaPreviousTrack, VkMediaPrevTrack);
    }

    public bool SearchAndPlay(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        string uri = BuildSearchUri(Provider, query);
        try
        {
            if (_openUri != null)
            {
                _openUri(uri);
                return true;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = uri,
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<MusicTrackInfo?> GetCurrentTrackAsync()
    {
        try
        {
            var session = await GetProviderSessionAsync();

            if (session != null)
            {
                var playback = session.GetPlaybackInfo();
                bool isPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                var media = await session.TryGetMediaPropertiesAsync();
                string title = media?.Title?.Trim() ?? string.Empty;
                string artist = media?.Artist?.Trim() ?? string.Empty;

                if (!string.IsNullOrWhiteSpace(title))
                {
                    var timeline = session.GetTimelineProperties();
                    TimeSpan duration = timeline.EndTime > timeline.StartTime
                        ? timeline.EndTime - timeline.StartTime
                        : TimeSpan.Zero;
                    TimeSpan position = timeline.Position > timeline.StartTime
                        ? timeline.Position - timeline.StartTime
                        : TimeSpan.Zero;

                    if (isPlaying && timeline.LastUpdatedTime != DateTimeOffset.MinValue)
                    {
                        position += DateTimeOffset.UtcNow - timeline.LastUpdatedTime;
                    }

                    if (duration > TimeSpan.Zero)
                    {
                        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
                        if (position > duration) position = duration;
                    }

                    byte[]? thumbnail = await GetThumbnailBytesAsync(media!, artist, title);
                    return new MusicTrackInfo(artist, title, isPlaying, position, duration, thumbnail);
                }
            }
        }
        catch
        {
            // Fallback на заголовок окна при сбое WinRT SMTC
        }

        return Provider == MusicProvider.Spotify ? await Task.Run(GetTrackFromWindowTitle) : null;
    }

    private async Task<byte[]?> GetThumbnailBytesAsync(
        GlobalSystemMediaTransportControlsSessionMediaProperties media,
        string artist,
        string title)
    {
        string key = $"{artist}|{title}";
        CachedThumbnail? cached = _cachedThumbnail;
        if (cached != null && string.Equals(cached.Key, key, StringComparison.Ordinal))
        {
            return cached.Bytes;
        }

        byte[]? bytes = null;
        if (media.Thumbnail != null)
        {
            try
            {
                using var stream = await media.Thumbnail.OpenReadAsync();
                using var netStream = stream.AsStreamForRead();
                using var ms = new MemoryStream();
                await netStream.CopyToAsync(ms);
                bytes = ms.Length > 0 ? ms.ToArray() : null;
            }
            catch
            {
                bytes = null;
            }
        }

        _cachedThumbnail = new CachedThumbnail(key, bytes);
        return bytes;
    }

    private MusicTrackInfo? GetTrackFromWindowTitle()
    {
        var processes = Process.GetProcessesByName("Spotify");
        try
        {
            foreach (var proc in processes)
            {
                string title = proc.MainWindowTitle?.Trim() ?? string.Empty;
                int separatorIndex = title.IndexOf(" - ", StringComparison.Ordinal);
                if (separatorIndex > 0)
                {
                    string artist = title[..separatorIndex].Trim();
                    string track = title[(separatorIndex + 3)..].Trim();
                    if (!string.IsNullOrWhiteSpace(track))
                    {
                        return new MusicTrackInfo(artist, track, true, TimeSpan.Zero, TimeSpan.Zero);
                    }
                }
            }
        }
        finally
        {
            foreach (var proc in processes)
            {
                proc.Dispose();
            }
        }

        return null;
    }
}
