using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface ISpeechRecognitionService : IDisposable
{
    event Action<string>? SpeechRecognized;
    event Action<string, string>? StatusReported;

    float MicrophoneGain { get; set; }

    Task InitializeAndStartAsync(CancellationToken ct = default);
}

public interface ISpeechRecognitionFactory
{
    ISpeechRecognitionService Create(SpeechRecognitionEngine engine, int deviceNumber, float microphoneGain = 1.0f);
}
