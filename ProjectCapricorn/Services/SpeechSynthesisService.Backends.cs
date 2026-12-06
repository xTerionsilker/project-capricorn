using ProjectCapricorn.Models;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.SpeechSynthesis;
using Sapi = System.Speech.Synthesis;

namespace ProjectCapricorn.Services;

public sealed partial class SpeechSynthesisService
{
    private Windows.Media.SpeechSynthesis.SpeechSynthesizer? _winRt;
    private Sapi.SpeechSynthesizer? _sapi;
    private MediaPlayer? _player;
    private IDisposable? _activeStream;

    private IReadOnlyList<SpeechVoiceInfo> CollectVoices()
    {
        var voices = new Dictionary<string, SpeechVoiceInfo>(StringComparer.OrdinalIgnoreCase);

        try
        {
            using var sapi = new Sapi.SpeechSynthesizer();
            foreach (Sapi.InstalledVoice installed in sapi.GetInstalledVoices())
            {
                Sapi.VoiceInfo info = installed.VoiceInfo;
                string id = info.Name ?? string.Empty;
                if (id.Length == 0) continue;
                voices[id] = new SpeechVoiceInfo(
                    id,
                    id,
                    info.Culture?.Name ?? string.Empty,
                    info.Gender == Sapi.VoiceGender.Female,
                    IsNatural: false);
            }
        }
        catch
        {
            // SAPI может быть недоступен — WinRT-голоса всё равно перечисляем.
        }

        try
        {
            foreach (VoiceInformation voice in Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices)
            {
                voices[voice.Id] = new SpeechVoiceInfo(
                    voice.Id,
                    voice.DisplayName,
                    voice.Language,
                    voice.Gender == VoiceGender.Female,
                    IsNatural: voice.DisplayName.Contains("Natural", StringComparison.OrdinalIgnoreCase) ||
                               voice.DisplayName.Contains("Online", StringComparison.OrdinalIgnoreCase));
            }
        }
        catch
        {
            // WinRT тоже может быть недоступен — останутся SAPI-голоса.
        }

        return voices.Values.OrderByDescending(voice => voice.PreferenceScore).ToList();
    }

    private async Task SpeakNativeAsync(
        string text, SpeechTone tone, string? voiceId, int speedPercent, CancellationToken ct)
    {
        try
        {
            _winRt ??= new Windows.Media.SpeechSynthesis.SpeechSynthesizer();
            if (voiceId != null)
            {
                foreach (VoiceInformation candidate in Windows.Media.SpeechSynthesis.SpeechSynthesizer.AllVoices)
                {
                    if (!string.Equals(candidate.Id, voiceId, StringComparison.OrdinalIgnoreCase)) continue;
                    _winRt.Voice = candidate;
                    break;
                }
            }

            SpeechSynthesisStream stream = await _winRt.SynthesizeSsmlToStreamAsync(BuildSsml(text, tone, speedPercent));
            if (ct.IsCancellationRequested)
            {
                stream.Dispose();
                return;
            }

            stream.Seek(0);
            _activeStream = stream;
            var player = new MediaPlayer
            {
                Source = MediaSource.CreateFromStream(stream, stream.ContentType),
                Volume = tone == SpeechTone.Whisper ? 0.45 : 0.85
            };
            _player = player;
            player.MediaEnded += (_, _) => StopPlayback();
            player.Play();
        }
        catch
        {
            StopPlayback();
            SpeakSapi(text, tone, voiceId, speedPercent);
        }
    }

    private void SpeakSapi(string text, SpeechTone tone, string? voiceId, int speedPercent)
    {
        try
        {
            _sapi ??= new Sapi.SpeechSynthesizer();
            if (voiceId != null) _sapi.SelectVoice(voiceId);
            int rate = Math.Clamp((speedPercent - 100) / 10, -10, 10);
            int toneRate = tone switch
            {
                SpeechTone.Whisper => -3,
                SpeechTone.Angry => 3,
                _ => 0
            };
            _sapi.Rate = Math.Clamp(rate + toneRate, -10, 10);
            _sapi.Volume = tone == SpeechTone.Whisper ? 45 : 85;
            _sapi.SpeakAsync(text);
        }
        catch
        {
            // Озвучивание не должно ломать работу облачка.
        }
    }

    private void StopPlayback()
    {
        MediaPlayer? player = _player;
        _player = null;
        if (player != null)
        {
            try { player.Pause(); } catch { }
            try { player.Source = null; } catch { }
        }

        IDisposable? stream = _activeStream;
        _activeStream = null;
        stream?.Dispose();
        player?.Dispose();
    }

    private void DisposeBackends()
    {
        StopPlayback();
        try { _winRt?.Dispose(); } catch { }
        try { _sapi?.Dispose(); } catch { }
        _winRt = null;
        _sapi = null;
    }
}
