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
    private static readonly string[] BrowserSessionTokens =
        ["chrome", "msedge", "edge", "brave", "opera", "vivaldi", "firefox", "yandex", "browser.exe", "arc", "youtube", "ytmusic", "_crx_"];

    private sealed record CachedThumbnail(string Key, byte[]? Bytes);

    private readonly Action<string>? _openUri;
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private volatile CachedThumbnail? _cachedThumbnail;

    public MusicProvider Provider { get; set; } = MusicProvider.Spotify;

    public MusicMediaService(Action<string>? openUri = null)
    {
        _openUri = openUri;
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

        if (provider == MusicProvider.Spotify)
        {
            return sourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase);
        }

        if (sourceAppUserModelId.Contains("Spotify", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (string token in BrowserSessionTokens)
        {
            if (sourceAppUserModelId.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string BuildSearchUri(MusicProvider provider, string query)
    {
        string encoded = Uri.EscapeDataString(query.Trim());
        return provider == MusicProvider.YouTubeMusic
            ? $"https://music.youtube.com/search?q={encoded}"
            : $"spotify:search:{encoded}";
    }

    private async Task<GlobalSystemMediaTransportControlsSession?> GetProviderSessionAsync()
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                _sessionManager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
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
                        return session;
                    }

                    firstMatch ??= session;
                }

                return firstMatch;
            }
            catch (COMException) when (attempt == 0)
            {
                _sessionManager = null;
            }
        }

        return null;
    }

    private async Task SendYouTubeMusicCommandAsync(
        Func<GlobalSystemMediaTransportControlsSession, Task<bool>> smtcAction,
        byte fallbackVk)
    {
        try
        {
            var session = await GetProviderSessionAsync();
            if (session != null && await smtcAction(session))
            {
                return;
            }
        }
        catch
        {
            // Fallback на системную медиа-клавишу при сбое WinRT SMTC
        }

        SendMediaKey(fallbackVk);
    }

    public void Play()
    {
        if (Provider == MusicProvider.YouTubeMusic)
        {
            _ = SendYouTubeMusicCommandAsync(async s => await s.TryPlayAsync(), VkMediaPlayPause);
            return;
        }
        SendSpotifyCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void Pause()
    {
        if (Provider == MusicProvider.YouTubeMusic)
        {
            _ = SendYouTubeMusicCommandAsync(async s => await s.TryPauseAsync(), VkMediaPlayPause);
            return;
        }
        SendSpotifyCommand(AppCommandMediaPlayPause, VkMediaPlayPause);
    }

    public void NextTrack()
    {
        if (Provider == MusicProvider.YouTubeMusic)
        {
            _ = SendYouTubeMusicCommandAsync(async s => await s.TrySkipNextAsync(), VkMediaNextTrack);
            return;
        }
        SendSpotifyCommand(AppCommandMediaNextTrack, VkMediaNextTrack);
    }

    public void PreviousTrack()
    {
        if (Provider == MusicProvider.YouTubeMusic)
        {
            _ = SendYouTubeMusicCommandAsync(async s => await s.TrySkipPreviousAsync(), VkMediaPrevTrack);
            return;
        }
        SendSpotifyCommand(AppCommandMediaPreviousTrack, VkMediaPrevTrack);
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
