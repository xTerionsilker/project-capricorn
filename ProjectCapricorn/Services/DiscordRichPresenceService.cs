using DiscordRPC;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed class DiscordRichPresenceService : IDisposable
{
    private const string ApplicationId = "1567968896277938266";
    private const string LargeImageAssetKey = "capri_logo";
    private const string SmallImageAssetKey = "capri_second";
    private const string ReleasesUrl = "https://github.com/xTerionsilker/project-capricorn/releases";
    private const string DownloadButtonLabel = "Скачать Capricorn";
    private const int MaxFieldLength = 128;

    private static readonly Button[] DefaultButtons =
    [
        new Button { Label = DownloadButtonLabel, Url = ReleasesUrl }
    ];

    private readonly object _syncLock = new();
    private DiscordRpcClient? _client;
    private bool _isEnabled;
    private bool _isDisposed;
    private string? _lastDetails;
    private string? _lastState;
    private bool _lastHasTimestamps;
    private DateTime _lastStartUtc;

    public void SetEnabled(bool enabled)
    {
        lock (_syncLock)
        {
            if (_isDisposed || _isEnabled == enabled) return;
            _isEnabled = enabled;

            if (enabled)
            {
                EnsureClientInitialized();
            }
            else
            {
                ShutdownClient();
            }
        }
    }

    public void UpdatePresence(SpotifyTrackInfo? track, SpeechRecognitionEngine engine)
    {
        lock (_syncLock)
        {
            if (_isDisposed || !_isEnabled) return;
            EnsureClientInitialized();
            if (_client == null || !_client.IsInitialized) return;

            string details = BuildDetails(track);
            string state = BuildState(engine);

            bool hasTimestamps = track is { IsPlaying: true } && track.Duration > TimeSpan.Zero;
            DateTime startUtc = hasTimestamps ? DateTime.UtcNow - track!.Position : default;
            DateTime endUtc = hasTimestamps ? startUtc + track!.Duration : default;

            bool timelineShifted = hasTimestamps != _lastHasTimestamps
                || (hasTimestamps && Math.Abs((startUtc - _lastStartUtc).TotalSeconds) > 3.0);

            if (details == _lastDetails && state == _lastState && !timelineShifted)
            {
                return;
            }
            var presence = new RichPresence
            {
                Details = details,
                State = state,
                Assets = new Assets
                {
                    LargeImageKey = LargeImageAssetKey,
                    LargeImageText = "Project Capricorn",
                    SmallImageKey = SmallImageAssetKey,
                    SmallImageText = track is { IsPlaying: true } ? "Spotify" : "Online"
                },
                Buttons = DefaultButtons,
                Timestamps = hasTimestamps ? new Timestamps(startUtc, endUtc) : null
            };

            try
            {
                _client.SetPresence(presence);
                _lastDetails = details;
                _lastState = state;
                _lastHasTimestamps = hasTimestamps;
                _lastStartUtc = startUtc;
            }
            catch
            {
                // Ошибки IPC Discord не должны прерывать работу приложения
            }
        }
    }

    public static string BuildDetails(SpotifyTrackInfo? track)
    {
        if (track == null || string.IsNullOrWhiteSpace(track.Title))
        {
            return "[IDLE] Ожидание команд";
        }

        string prefix = track.IsPlaying ? "♫ " : "⏸ ";
        string text = string.IsNullOrWhiteSpace(track.Artist)
            ? $"{prefix}{track.Title}"
            : $"{prefix}{track.Artist} — {track.Title}";

        return text.Length <= MaxFieldLength ? text : text[..(MaxFieldLength - 1)] + "…";
    }

    public static string BuildState(SpeechRecognitionEngine engine)
    {
        string engineName = engine switch
        {
            SpeechRecognitionEngine.Whisper => "WHISPER",
            SpeechRecognitionEngine.Sherpa => "SHERPA",
            _ => "VOSK"
        };
        return $"Модель STT: {engineName}";
    }

    private void EnsureClientInitialized()
    {
        if (_client != null) return;
        try
        {
            var client = new DiscordRpcClient(ApplicationId);
            client.Initialize();
            _client = client;
        }
        catch
        {
            _client = null;
        }
    }

    private void ShutdownClient()
    {
        if (_client == null) return;
        try
        {
            if (_client.IsInitialized) _client.ClearPresence();
            _client.Dispose();
        }
        catch { }
        finally
        {
            _client = null;
            _lastDetails = null;
            _lastState = null;
            _lastHasTimestamps = false;
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _isEnabled = false;
            ShutdownClient();
        }
    }
}
