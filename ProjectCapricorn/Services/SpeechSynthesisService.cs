using System.Security;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Локальный TTS для реплик Капри. Приоритет — натуральные голоса Windows (WinRT),
/// при их отсутствии используется классический SAPI через <c>System.Speech</c>.
/// Ни один вариант не отправляет текст в сеть.
/// </summary>
public sealed partial class SpeechSynthesisService : ISpeechOutput
{
    private readonly Func<string, SpeechTone, string?, CancellationToken, Task>? _speakOverride;
    private readonly Lazy<IReadOnlyList<SpeechVoiceInfo>> _voices;
    private CancellationTokenSource? _activeSpeak;
    private bool _disposed;

    public SpeechSynthesisService(
        Func<string, SpeechTone, string?, CancellationToken, Task>? speakOverride = null,
        Func<IReadOnlyList<SpeechVoiceInfo>>? voicesOverride = null)
    {
        _speakOverride = speakOverride;
        _voices = new Lazy<IReadOnlyList<SpeechVoiceInfo>>(
            () => voicesOverride?.Invoke() ?? CollectVoices(),
            LazyThreadSafetyMode.PublicationOnly);
    }

    /// <inheritdoc />
    public bool IsEnabled { get; set; } = true;

    /// <inheritdoc />
    public string? SelectedVoiceId { get; set; }

    /// <inheritdoc />
    public int SpeedPercent { get; set; } = 125;

    /// <inheritdoc />
    public IReadOnlyList<SpeechVoiceInfo> GetVoices() => _voices.Value;

    /// <inheritdoc />
    public void Speak(string text, SpeechTone tone = SpeechTone.Normal)
    {
        if (_disposed || !IsEnabled || string.IsNullOrWhiteSpace(text)) return;

        Cancel();
        var cts = new CancellationTokenSource();
        _activeSpeak = cts;
        string? voiceId = SelectedVoiceId ?? GetVoices().PreferredVoiceId();
        int speed = Math.Clamp(SpeedPercent, 80, 200);
        Func<string, SpeechTone, string?, CancellationToken, Task> speak = _speakOverride is not null
            ? _speakOverride
            : (t, speechTone, voice, token) => SpeakNativeAsync(t, speechTone, voice, speed, token);
        _ = speak(text, tone, voiceId, cts.Token);
    }

    /// <inheritdoc />
    public void Cancel()
    {
        CancellationTokenSource? previous = _activeSpeak;
        _activeSpeak = null;
        previous?.Cancel();
        previous?.Dispose();
        StopPlayback();
    }

    /// <summary>Формирует SSML с окраской и скоростью для WinRT-синтезатора.</summary>
    /// <param name="text">Реплика.</param>
    /// <param name="tone">Окраска.</param>
    /// <param name="speedPercent">Скорость в процентах (100 — обычная).</param>
    public static string BuildSsml(string text, SpeechTone tone, int speedPercent = 125)
    {
        int speed = Math.Clamp(speedPercent, 80, 200);
        int effective = tone switch
        {
            SpeechTone.Whisper => Math.Max(70, speed - 20),
            SpeechTone.Angry => Math.Min(200, speed + 25),
            _ => speed
        };
        string rate = effective >= 100 ? $"+{effective - 100}%" : $"-{100 - effective}%";
        string pitch = tone switch
        {
            SpeechTone.Whisper => "x-low",
            SpeechTone.Angry => "high",
            _ => "medium"
        };
        string volume = tone == SpeechTone.Whisper ? "45" : "85";
        string safeText = SecurityElement.Escape(text) ?? string.Empty;
        return $"<speak version='1.0' xmlns='http://www.w3.org/2001/10/Synthesis' xml:lang='ru-RU'>" +
               $"<prosody rate='{rate}' pitch='{pitch}' volume='{volume}'>{safeText}</prosody></speak>";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Cancel();
        DisposeBackends();
        GC.SuppressFinalize(this);
    }
}
