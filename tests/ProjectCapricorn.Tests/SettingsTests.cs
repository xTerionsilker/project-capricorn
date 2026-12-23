using System.IO;
using System.Windows.Input;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SettingsTests
{
    [Fact]
    public void AppSettings_DefaultIdleTimeout_IsFiveSeconds()
    {
        var settings = new AppSettings();
        Assert.Equal(5, settings.IdleTimeoutSeconds);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(0)]
    public void SettingsWindow_AllowedTimeouts_ContainsExpectedValues(int timeout)
    {
        Assert.Contains(timeout, SettingsWindow.AllowedTimeouts);
    }

    [Theory]
    [InlineData(0, "[∞]")]
    [InlineData(5, "[5 сек]")]
    public void SettingsWindow_FormatTimeoutLabel_FormatsInfiniteAndFinite(int timeout, string expected)
    {
        Assert.Equal(expected, SettingsWindow.FormatTimeoutLabel(timeout));
    }

    [Fact]
    public void AppSettings_DefaultScreenGlitchLevel_IsWeak()
    {
        var settings = new AppSettings();
        Assert.Equal(ScreenGlitchLevel.Weak, settings.ScreenGlitchLevel);
    }

    [Fact]
    public void SettingsWindow_AllowedGlitchLevels_ContainsAllFiveLevelsInOrder()
    {
        ScreenGlitchLevel[] expected =
        [
            ScreenGlitchLevel.Off,
            ScreenGlitchLevel.Weak,
            ScreenGlitchLevel.Medium,
            ScreenGlitchLevel.Strong,
            ScreenGlitchLevel.Horrible
        ];
        Assert.Equal(expected, SettingsWindow.AllowedGlitchLevels);
        Assert.Equal(["Выкл", "Слабые", "Средние", "Сильные", "Ужасные"], SettingsWindow.GlitchLevelLabels);
    }

    [Fact]
    public void AppSettings_DefaultSpeechEngine_IsGigaAM()
    {
        var settings = new AppSettings();
        Assert.Equal(SpeechRecognitionEngine.GigaAM, settings.SpeechEngine);
    }

    [Fact]
    public void SettingsWindow_AllowedSpeechEngines_ContainsRemainingTwoInOrder()
    {
        SpeechRecognitionEngine[] expected =
        [
            SpeechRecognitionEngine.Sherpa,
            SpeechRecognitionEngine.GigaAM
        ];
        Assert.Equal(expected, SettingsWindow.AllowedSpeechEngines);
        Assert.Equal(["SHERPA", "GIGAAM-V4"], SettingsWindow.SpeechEngineLabels);
    }

    [Fact]
    public void DiscordRichPresenceService_BuildState_FormatsGigaAmEngine()
    {
        Assert.Equal("Модель STT: GIGAAM-V4", DiscordRichPresenceService.BuildState(SpeechRecognitionEngine.GigaAM));
    }

    [Fact]
    public void DiscordRichPresenceService_BuildState_UnknownEngine_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiscordRichPresenceService.BuildState((SpeechRecognitionEngine)99));

    [Fact]
    public void AppSettings_DefaultDiscordRpcEnabled_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.DiscordRpcEnabled);
    }

    [Fact]
    public void AppSettings_DefaultAutoDownloadUpdates_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.AutoDownloadUpdates);
    }

    [Fact]
    public void DiscordRichPresenceService_BuildDetails_FormatsPlayingPausedAndIdle()
    {
        Assert.Equal("[IDLE] Ожидание команд", DiscordRichPresenceService.BuildDetails(null));

        var playing = new MusicTrackInfo("Daft Punk", "Veridis Quo", true, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(5));
        Assert.Equal("♫ Daft Punk — Veridis Quo", DiscordRichPresenceService.BuildDetails(playing));

        var paused = playing with { IsPlaying = false };
        Assert.Equal("⏸ Daft Punk — Veridis Quo", DiscordRichPresenceService.BuildDetails(paused));
    }

    [Fact]
    public void DiscordRichPresenceService_BuildDetails_TruncatesLongTrack()
    {
        string longTitle = new('A', 150);
        var track = new MusicTrackInfo("Artist", longTitle, true, TimeSpan.Zero, TimeSpan.Zero);
        string details = DiscordRichPresenceService.BuildDetails(track);

        Assert.Equal(128, details.Length);
        Assert.EndsWith("…", details);
    }

    [Theory]
    [InlineData(SpeechRecognitionEngine.Sherpa, "Модель STT: SHERPA")]
    public void DiscordRichPresenceService_BuildState_FormatsEngine(SpeechRecognitionEngine engine, string expected)
    {
        Assert.Equal(expected, DiscordRichPresenceService.BuildState(engine));
    }

    [Fact]
    public void AppSettings_DefaultDiscordOptions_AreAllTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.DiscordShowTrack);
        Assert.True(settings.DiscordShowTimestamps);
        Assert.True(settings.DiscordShowSpeechEngine);
        Assert.True(settings.DiscordShowVersion);
        Assert.True(settings.DiscordShowDownloadButton);
        Assert.True(settings.DiscordShowAssets);
    }

    [Theory]
    [InlineData(true, true, "Версия: 0.5.0-alpha | Модель STT: SHERPA")]
    [InlineData(true, false, "Модель STT: SHERPA")]
    [InlineData(false, true, "Версия: 0.5.0-alpha")]
    [InlineData(false, false, null)]
    public void DiscordRichPresenceService_BuildState_RespectsVersionAndEngineFlags(
        bool showEngine,
        bool showVersion,
        string? expected)
    {
        string? actual = DiscordRichPresenceService.BuildState(
            SpeechRecognitionEngine.Sherpa,
            "0.5.0-alpha",
            showEngine,
            showVersion);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void DiscordRichPresenceService_BuildPresence_RespectsElementToggles()
    {
        var track = new MusicTrackInfo("Daft Punk", "Veridis Quo", true, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(5));
        var timestamps = new DiscordRPC.Timestamps(DateTime.UtcNow, DateTime.UtcNow.AddMinutes(5));

        var full = DiscordRichPresenceService.BuildPresence(
            track,
            SpeechRecognitionEngine.Sherpa,
            "0.5.0-alpha",
            new DiscordPresenceOptions(),
            timestamps);

        Assert.Equal("♫ Daft Punk — Veridis Quo", full.Details);
        Assert.Equal("Версия: 0.5.0-alpha | Модель STT: SHERPA", full.State);
        Assert.NotNull(full.Assets);
        Assert.Equal("Project Capricorn v0.5.0-alpha", full.Assets.LargeImageText);
        Assert.NotNull(full.Buttons);
        Assert.Single(full.Buttons);
        Assert.Equal("Сайт Capricorn", full.Buttons[0].Label);
        Assert.Equal("https://xterionsilker.github.io/ProjectCapricorn.github.io/", full.Buttons[0].Url);
        Assert.NotNull(full.Timestamps);

        var minimal = DiscordRichPresenceService.BuildPresence(
            track,
            SpeechRecognitionEngine.Sherpa,
            "0.5.0-alpha",
            new DiscordPresenceOptions(
                ShowTrack: false,
                ShowTimestamps: false,
                ShowSpeechEngine: false,
                ShowVersion: false,
                ShowDownloadButton: false,
                ShowAssets: false),
            timestamps);

        Assert.Null(minimal.Details);
        Assert.Null(minimal.State);
        Assert.Null(minimal.Assets);
        Assert.Null(minimal.Buttons);
        Assert.Null(minimal.Timestamps);
    }

    [Fact]
    public void AppSettings_DefaultMusicIslandEnabled_IsTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.MusicIslandEnabled);
    }

    [Fact]
    public void AppSettings_DefaultIslandAnchors_MatchExpectedDefaults()
    {
        var settings = new AppSettings();
        var anchors = IslandAnchors.FromSettings(settings);

        Assert.Equal(IslandAnchor.TopCenter, anchors.Music);
        Assert.Equal(IslandAnchor.TopRight, anchors.Battery);
        Assert.Equal(IslandAnchor.TopLeft, anchors.Performance);
        Assert.Equal(8, IslandAnchorInfo.All.Count);
    }

    [Theory]
    [InlineData(0, 0, "00:00")]
    [InlineData(-5, 0, "00:00")]
    [InlineData(65, 0, "01:05")]
    [InlineData(3661, 0, "01:01:01")]
    public void MusicIsland_FormatDuration_FormatsCorrectly(int seconds, int _, string expected)
    {
        string actual = ProjectCapricorn.Views.MusicIslandWindow.FormatDuration(TimeSpan.FromSeconds(seconds));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(0, 0, 0.0)]
    [InlineData(30, 120, 0.25)]
    [InlineData(150, 120, 1.0)]
    [InlineData(-10, 120, 0.0)]
    public void MusicIsland_CalculateProgressRatio_ClampsCorrectly(int posSec, int durSec, double expected)
    {
        double actual = ProjectCapricorn.Views.MusicIslandWindow.CalculateProgressRatio(
            TimeSpan.FromSeconds(posSec),
            TimeSpan.FromSeconds(durSec));
        Assert.Equal(expected, actual, 3);
    }

    [Fact]
    public void AppSettings_DefaultMusicProvider_IsSpotify()
    {
        var settings = new AppSettings();
        Assert.Equal(MusicProvider.Spotify, settings.MusicProvider);
    }

    [Fact]
    public void SettingsWindow_AllowedMusicProviders_ContainsSpotifyOnly()
    {
        Assert.Equal([MusicProvider.Spotify], SettingsWindow.AllowedMusicProviders);
        Assert.Equal(["Spotify"], SettingsWindow.MusicProviderLabels);
    }

    [Fact]
    public void SettingsWindow_FormatRemainingReminderTime_FormatsAllStates()
    {
        Assert.Equal("[отключено]", SettingsWindow.FormatRemainingReminderTime(TimeSpan.FromMinutes(5), enabled: false));
        Assert.Equal("[ожидание…]", SettingsWindow.FormatRemainingReminderTime(null, enabled: true));
        Assert.Equal("[скоро]", SettingsWindow.FormatRemainingReminderTime(TimeSpan.Zero, enabled: true));
        Assert.Equal("[через 05:09]", SettingsWindow.FormatRemainingReminderTime(TimeSpan.FromSeconds(309), enabled: true));
        Assert.Equal("[через 01:05:00]", SettingsWindow.FormatRemainingReminderTime(TimeSpan.FromMinutes(65), enabled: true));
    }

    [Fact]
    public void AppSettings_DefaultLaunchPresets_ContainHikkaAndTyZhProgrammist()
    {
        var settings = new AppSettings();

        Assert.Equal(2, settings.LaunchPresets.Count);
        Assert.Equal("Хикка", settings.LaunchPresets[0].Name);
        Assert.Equal(["спотифай", "дискорд", "стим", "телеграм"], settings.LaunchPresets[0].Applications);
        Assert.Equal("Тыж программист", settings.LaunchPresets[1].Name);
        Assert.Equal(["вс код", "спотифай", "браузер"], settings.LaunchPresets[1].Applications);
    }

    [Fact]
    public async Task SettingsService_SaveLoad_RoundTripsLaunchPresets()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"CapriSettingsTest_{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");
        try
        {
            var service = new SettingsService(settingsPath);
            var modified = new AppSettings
            {
                LaunchPresets =
                [
                    new LaunchPreset { Name = "Мой пресет", Applications = ["chrome", "spotify"] }
                ]
            };
            service.Save(modified);

            await service.FlushAsync();
            AppSettings reloaded = service.Load();

            Assert.Single(reloaded.LaunchPresets);
            Assert.Equal("Мой пресет", reloaded.LaunchPresets[0].Name);
            Assert.Equal(["chrome", "spotify"], reloaded.LaunchPresets[0].Applications);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AppSettings_DefaultFirstRunCompleted_IsFalse()
    {
        var settings = new AppSettings();

        Assert.False(settings.FirstRunCompleted);
    }

    [Fact]
    public async Task SettingsService_SaveLoad_RoundTripsFirstRunCompleted()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"CapriSettingsTest_{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");
        try
        {
            var service = new SettingsService(settingsPath);
            var settings = new AppSettings();
            for (int i = 0; i < 100; i++)
            {
                settings.FirstRunCompleted = i % 2 == 1;
                service.Save(settings);
            }
            settings.FirstRunCompleted = false;
            Assert.True(service.Load().FirstRunCompleted);

            await service.FlushAsync();
            AppSettings reloaded = service.Load();

            Assert.True(reloaded.FirstRunCompleted);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task SettingsService_Reset_RestoresAllDefaultsAndPersists()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"CapriSettingsTest_{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");
        try
        {
            var service = new SettingsService(settingsPath);
            var modified = new AppSettings
            {
                ScalePercent = 200,
                IdleTimeoutSeconds = 10,
                ScreenGlitchLevel = ScreenGlitchLevel.Horrible,
                SpeechEngine = SpeechRecognitionEngine.Sherpa,
                SoundEnabled = false,
                SoundVolume = 0.2,
                DiscordRpcEnabled = false,
                ResourceLimitEnabled = true,
                UsbTriggerVolumeSerial = "ABCD-1234",
                Keybinds = [new SettingKeybind { Setting = BindableSetting.SoundEnabled }],
                LaunchPresets = [new LaunchPreset { Name = "Временный", Applications = ["chrome"] }]
            };
            service.Save(modified);

            AppSettings reset = service.Reset();
            await service.FlushAsync();
            AppSettings reloaded = service.Load();

            Assert.Equal(100, reset.ScalePercent);
            Assert.Equal(5, reset.IdleTimeoutSeconds);
            Assert.Equal(ScreenGlitchLevel.Weak, reset.ScreenGlitchLevel);
            Assert.Equal(SpeechRecognitionEngine.GigaAM, reset.SpeechEngine);
            Assert.True(reset.SoundEnabled);
            Assert.Equal(0.3, reset.SoundVolume);
            Assert.True(reset.DiscordRpcEnabled);
            Assert.Equal(MusicProvider.Spotify, reset.MusicProvider);
            Assert.False(reset.ResourceLimitEnabled);
            Assert.Null(reset.UsbTriggerVolumeSerial);
            Assert.Equal(2, reset.LaunchPresets.Count);
            Assert.Equal("Хикка", reset.LaunchPresets[0].Name);
            Assert.Equal("Тыж программист", reset.LaunchPresets[1].Name);
            AssertDefaultKeybinds(reset.Keybinds);

            Assert.Equal(reset.ScalePercent, reloaded.ScalePercent);
            Assert.Equal(reset.SpeechEngine, reloaded.SpeechEngine);
            AssertDefaultKeybinds(reloaded.Keybinds);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"ScalePercent\":200,\"NoSuchProperty\":1}")]
    [InlineData("{\"ScalePercent\":200,\"SpeechEngine\":3}")]
    [InlineData("{\"ScalePercent\":200,\"Keybinds\":null}")]
    [InlineData("{\"ScalePercent\":200,\"LaunchPresets\":null}")]
    [InlineData("{\"ScalePercent\":200,\"LaunchPresets\":[{\"Name\":\"\",\"Applications\":[\"chrome\"]}]}")]
    [InlineData("{\"ScalePercent\":200,\"LaunchPresets\":[{\"Name\":\"А\",\"Applications\":[\"\"]}]}")]
    [InlineData("{\"ScalePercent\":200,\"LaunchPresets\":[{\"Name\":\"А\",\"Applications\":[\"chrome\"]},{\"Name\":\"а\",\"Applications\":[\"spotify\"]}]}")]
    public void SettingsService_Load_InvalidFile_ResetsToDefaults(string json)
    {
        AppSettings loaded = LoadSettingsFromJson(json);

        Assert.Equal(100, loaded.ScalePercent);
        Assert.Equal(SpeechRecognitionEngine.GigaAM, loaded.SpeechEngine);
        Assert.NotNull(loaded.Keybinds);
        AssertDefaultKeybinds(loaded.Keybinds);
        Assert.Equal(2, loaded.LaunchPresets.Count);
        Assert.Equal("Хикка", loaded.LaunchPresets[0].Name);
    }

    [Fact]
    public void SettingsService_Load_PartialValidFile_KeepsProvidedValues()
    {
        AppSettings loaded = LoadSettingsFromJson("{\"ScalePercent\":200}");

        Assert.Equal(200, loaded.ScalePercent);
        Assert.Equal(SpeechRecognitionEngine.GigaAM, loaded.SpeechEngine);
        Assert.Equal(2, loaded.LaunchPresets.Count);
        Assert.Equal("Тыж программист", loaded.LaunchPresets[1].Name);
    }

    private static void AssertDefaultKeybinds(List<SettingKeybind> keybinds)
    {
        var modifiers = ModifierKeys.Control | ModifierKeys.Alt;
        Assert.Equal(4, keybinds.Count);
        Assert.Equal(
            [BindableSetting.ResourceLimit, BindableSetting.DiscordRpc, BindableSetting.FocusMode, BindableSetting.OpenPlanner],
            keybinds.Select(b => b.Setting).ToArray());
        Assert.All(keybinds, bind => Assert.Equal(modifiers, bind.Modifiers));
        Assert.Equal([Key.Space, Key.A, Key.Z, Key.P], keybinds.Select(b => b.Key).ToArray());
    }

    private static AppSettings LoadSettingsFromJson(string json)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"CapriSettingsTest_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            string settingsPath = Path.Combine(tempDir, "settings.json");
            File.WriteAllText(settingsPath, json);
            return new SettingsService(settingsPath).Load();
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }
}
