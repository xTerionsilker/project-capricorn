using DiscordRPC;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IDiscordRichPresenceService : IDisposable
{
    void SetEnabled(bool enabled);
    void UpdatePresence(
        MusicTrackInfo? track,
        SpeechRecognitionEngine engine,
        string? appVersion = null,
        DiscordPresenceOptions? options = null);
}

public sealed class DiscordRichPresenceService : IDiscordRichPresenceService
{
    private const string ApplicationId = "1567968896277938266";
    private const string LargeImageAssetKey = "capri_logo";
    private const string SmallImageAssetKey = "capri_second";
    private const string ProjectWebsiteUrl = "https://xterionsilker.github.io/ProjectCapricorn.github.io/";
    private const string WebsiteButtonLabel = "Сайт Capricorn";
    private const int MaxFieldLength = 128;

    private static readonly Button[] DefaultButtons =
    [
        new Button { Label = WebsiteButtonLabel, Url = ProjectWebsiteUrl }
    ];

    private readonly object _syncLock = new();
    private DiscordRpcClient? _client;
    private bool _isEnabled;
    private bool _isDisposed;
    private string? _lastDetails;
    private string? _lastState;
    private string? _lastAppVersion;
    private DiscordPresenceOptions _lastOptions;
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

    private static readonly DiscordPresenceOptions DefaultOptions = new();
    private string? _lastTrackTitle;
    private string? _lastTrackArtist;
    private bool _lastTrackPlaying;
    private SpeechRecognitionEngine _lastEngine;

    public void UpdatePresence(
        MusicTrackInfo? track,
        SpeechRecognitionEngine engine,
        string? appVersion = null,
        DiscordPresenceOptions? options = null)
    {
        lock (_syncLock)
        {
            if (_isDisposed || !_isEnabled) return;
            EnsureClientInitialized();
            if (_client == null || !_client.IsInitialized) return;

            var resolvedOptions = options ?? DefaultOptions;
            bool hasTimestamps = resolvedOptions.ShowTrack
                && resolvedOptions.ShowTimestamps
                && track is { IsPlaying: true }
                && track.Duration > TimeSpan.Zero;
            DateTime startUtc = hasTimestamps ? DateTime.UtcNow - track!.Position : default;
            DateTime endUtc = hasTimestamps ? startUtc + track!.Duration : default;

            bool timelineShifted = hasTimestamps != _lastHasTimestamps
                || (hasTimestamps && Math.Abs((startUtc - _lastStartUtc).TotalSeconds) > 3.0);

            string? trackTitle = track?.Title;
            string? trackArtist = track?.Artist;
            bool trackPlaying = track?.IsPlaying ?? false;

            if (_lastDetails != null
                && trackTitle == _lastTrackTitle
                && trackArtist == _lastTrackArtist
                && trackPlaying == _lastTrackPlaying
                && engine == _lastEngine
                && appVersion == _lastAppVersion
                && resolvedOptions == _lastOptions
                && !timelineShifted)
            {
                return;
            }

            string? details = resolvedOptions.ShowTrack ? BuildDetails(track) : null;
            string? state = BuildState(engine, appVersion, resolvedOptions.ShowSpeechEngine, resolvedOptions.ShowVersion);

            if (details == _lastDetails
                && state == _lastState
                && appVersion == _lastAppVersion
                && resolvedOptions == _lastOptions
                && !timelineShifted)
            {
                _lastTrackTitle = trackTitle;
                _lastTrackArtist = trackArtist;
                _lastTrackPlaying = trackPlaying;
                _lastEngine = engine;
                return;
            }

            var presence = BuildPresence(
                track,
                engine,
                appVersion,
                resolvedOptions,
                hasTimestamps ? new Timestamps(startUtc, endUtc) : null);

            try
            {
                _client.SetPresence(presence);
                _lastDetails = details;
                _lastState = state;
                _lastTrackTitle = trackTitle;
                _lastTrackArtist = trackArtist;
                _lastTrackPlaying = trackPlaying;
                _lastEngine = engine;
                _lastAppVersion = appVersion;
                _lastOptions = resolvedOptions;
                _lastHasTimestamps = hasTimestamps;
                _lastStartUtc = startUtc;
            }
            catch
            {
                // Ошибки IPC Discord не должны прерывать работу приложения
            }
        }
    }

    public static string BuildDetails(MusicTrackInfo? track)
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
            SpeechRecognitionEngine.Sherpa => "SHERPA",
            SpeechRecognitionEngine.GigaAM => "GIGAAM-V4",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, "Неизвестный движок распознавания речи.")
        };
        return $"Модель STT: {engineName}";
    }

    public static string? BuildState(
        SpeechRecognitionEngine engine,
        string? appVersion,
        bool showSpeechEngine = true,
        bool showVersion = true)
    {
        string? versionPart = showVersion && !string.IsNullOrWhiteSpace(appVersion)
            ? $"Версия: {appVersion}"
            : null;
        string? enginePart = showSpeechEngine ? BuildState(engine) : null;

        if (versionPart != null && enginePart != null)
        {
            string combined = $"{versionPart} | {enginePart}";
            return combined.Length <= MaxFieldLength ? combined : combined[..(MaxFieldLength - 1)] + "…";
        }

        string? result = versionPart ?? enginePart;
        if (result == null) return null;
        return result.Length <= MaxFieldLength ? result : result[..(MaxFieldLength - 1)] + "…";
    }

    public static RichPresence BuildPresence(
        MusicTrackInfo? track,
        SpeechRecognitionEngine engine,
        string? appVersion,
        DiscordPresenceOptions options,
        Timestamps? timestamps = null)
    {
        string? largeImageText = options.ShowVersion && !string.IsNullOrWhiteSpace(appVersion)
            ? $"Project Capricorn v{appVersion}"
            : "Project Capricorn";

        return new RichPresence
        {
            Details = options.ShowTrack ? BuildDetails(track) : null,
            State = BuildState(engine, appVersion, options.ShowSpeechEngine, options.ShowVersion),
            Assets = options.ShowAssets
                ? new Assets
                {
                    LargeImageKey = LargeImageAssetKey,
                    LargeImageText = largeImageText,
                    SmallImageKey = SmallImageAssetKey,
                    SmallImageText = options.ShowTrack
                        ? (track is { IsPlaying: true } ? "Spotify" : "Online")
                        : "Project Capricorn"
                }
                : null,
            Buttons = options.ShowDownloadButton ? DefaultButtons : null,
            Timestamps = options.ShowTrack && options.ShowTimestamps ? timestamps : null
        };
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
            _lastAppVersion = null;
            _lastOptions = default;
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
