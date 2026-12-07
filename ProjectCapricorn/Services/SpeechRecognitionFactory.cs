using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed class SpeechRecognitionFactory : ISpeechRecognitionFactory
{
    public ISpeechRecognitionService Create(
        SpeechRecognitionEngine engine,
        int deviceNumber,
        float microphoneGain = 1.0f) => engine switch
    {
        SpeechRecognitionEngine.Sherpa => new SherpaSpeechRecognitionService(deviceNumber, microphoneGain),
        SpeechRecognitionEngine.GigaAM => new GigaAmSpeechRecognitionService(deviceNumber, microphoneGain),
        _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, "Неизвестный движок распознавания речи.")
    };
}
