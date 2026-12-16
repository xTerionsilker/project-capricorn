using System.IO;
using System.Reflection;
using NAudio.Wave;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

// Настоящий WaveOut на дефолтном устройстве вывода машины. По умолчанию пропускается
// (нужно реальное аудиоустройство): CAPRICORN_INTEGRATION_TESTS=1 перед dotnet test.
[Trait("Category", "Integration")]
public class SoundServiceIntegrationTests
{
    [Fact]
    public void Play_AfterOutputStreamStopped_RecreatesRealOutputDevice()
    {
        if (!IntegrationTestGate.IsOptedIn) return;

        using var service = new SoundService(relativePath =>
        {
            string fullPath = FindRepoFile(relativePath);
            return File.Exists(fullPath) ? File.OpenRead(fullPath) : null;
        });

        service.Play(SoundEffect.UiClick);
        IWavePlayer first = GetOutputDevice(service);
        AssertPlaying(first);

        // Имитируем смерть потока от исчезновения устройства (наушники выключили):
        // PlaybackStopped + PlaybackState.Stopped — тот же путь, что при реальной потере девайса.
        first.Stop();

        service.Play(SoundEffect.UiClick);
        IWavePlayer second = GetOutputDevice(service);

        Assert.NotSame(first, second);
        AssertPlaying(second);
    }

    private static void AssertPlaying(IWavePlayer player)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(500);
        while (player.PlaybackState != PlaybackState.Playing && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10);
        }

        Assert.Equal(PlaybackState.Playing, player.PlaybackState);
    }

    private static IWavePlayer GetOutputDevice(SoundService service)
    {
        var field = typeof(SoundService).GetField("_outputDevice", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var device = field!.GetValue(service) as IWavePlayer;
        Assert.True(device != null, "SoundService не создал выходное устройство (нет дефолтного render-девайса?)");
        return device!;
    }

    private static string FindRepoFile(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 10 && dir != null; depth++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "ProjectCapricorn", relativePath);
            if (File.Exists(candidate)) return candidate;
        }

        return Path.Combine(AppContext.BaseDirectory, relativePath);
    }
}
