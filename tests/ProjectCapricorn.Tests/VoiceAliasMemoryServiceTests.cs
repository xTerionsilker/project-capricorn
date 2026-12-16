using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public sealed class VoiceAliasMemoryServiceTests : IDisposable
{
    private readonly string _folder;
    private readonly string _file;

    public VoiceAliasMemoryServiceTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "capricorn-voice-alias-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        _file = Path.Combine(_folder, "voice_aliases.json");
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch { }
    }

    [Fact]
    public void Learn_AndTryMatch_RoundTripsThroughFile()
    {
        var service = new VoiceAliasMemoryService(_file);

        service.Learn("павуза", "pause");

        Assert.Equal("pause", service.TryMatch("павуза"));
        Assert.Null(service.TryMatch("что-то другое"));

        var reloaded = new VoiceAliasMemoryService(_file);
        Assert.Equal("pause", reloaded.TryMatch("павуза"));
        Assert.Single(reloaded.Entries);
    }

    [Fact]
    public void Learn_SameTranscriptWithNewIntent_ReplacesIntent()
    {
        var service = new VoiceAliasMemoryService(_file);

        service.Learn("стоп", "pause");
        service.Learn("стоп", "next");

        Assert.Equal("next", service.TryMatch("стоп"));
        Assert.Single(service.Entries);
    }

    [Fact]
    public void Constructor_CorruptedFile_StartsEmptyAndLearnsOver()
    {
        File.WriteAllText(_file, "{ это не json ]");

        var service = new VoiceAliasMemoryService(_file);

        Assert.Empty(service.Entries);
        service.Learn("павуза", "pause");
        Assert.Equal("pause", new VoiceAliasMemoryService(_file).TryMatch("павуза"));
    }

    [Fact]
    public void Learn_BeyondCap_DropsOldestEntries()
    {
        var service = new VoiceAliasMemoryService(_file);

        for (int i = 0; i < VoiceAliasMemoryService.MaxEntries + 5; i++)
        {
            service.Learn($"транскрипт{i}", "pause");
        }

        Assert.Equal(VoiceAliasMemoryService.MaxEntries, service.Entries.Count);
        Assert.Null(service.TryMatch("транскрипт0"));
        Assert.Equal("pause", service.TryMatch($"транскрипт{VoiceAliasMemoryService.MaxEntries + 4}"));
    }
}
