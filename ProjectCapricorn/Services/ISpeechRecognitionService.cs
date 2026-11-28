namespace ProjectCapricorn.Services;

public interface ISpeechRecognitionService : IDisposable
{
    event Action<string>? SpeechRecognized;
    event Action<string, string>? StatusReported;

    Task InitializeAndStartAsync(CancellationToken ct = default);
}
