using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Фабрика движков распознавания речи.
/// </summary>
public sealed class SpeechRecognitionFactory : ISpeechRecognitionFactory
{
    public ISpeechRecognitionService Create(
        SpeechRecognitionEngine engine,
        int deviceNumber,
        float microphoneGain = 1.0f) => engine switch
    {
        SpeechRecognitionEngine.Whisper => new WhisperSpeechRecognitionService(deviceNumber, microphoneGain),
        SpeechRecognitionEngine.Sherpa => new SherpaSpeechRecognitionService(deviceNumber, microphoneGain),
        SpeechRecognitionEngine.GigaAM => new GigaAmSpeechRecognitionService(deviceNumber, microphoneGain),
        SpeechRecognitionEngine.Vosk => new VoskSpeechRecognitionService(deviceNumber, microphoneGain),
        _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, "Неизвестный движок распознавания речи.")
    };
}
