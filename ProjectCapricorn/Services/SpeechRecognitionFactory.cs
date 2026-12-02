using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Фабрика движков распознавания речи.
/// </summary>
public sealed class SpeechRecognitionFactory : ISpeechRecognitionFactory
{
    public ISpeechRecognitionService Create(SpeechRecognitionEngine engine, int deviceNumber) => engine switch
    {
        SpeechRecognitionEngine.Whisper => new WhisperSpeechRecognitionService(deviceNumber),
        SpeechRecognitionEngine.Sherpa => new SherpaSpeechRecognitionService(deviceNumber),
        SpeechRecognitionEngine.GigaAM => new GigaAmSpeechRecognitionService(deviceNumber),
        _ => new VoskSpeechRecognitionService(deviceNumber)
    };
}
