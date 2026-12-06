using System;
using System.Collections.Generic;
using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ModAssetServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(), "ProjectCapricornModTests_" + Guid.NewGuid().ToString("N"));

    public ModAssetServiceTests() => Directory.CreateDirectory(_tempRoot);

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
        }
    }

    private string CreatePack(string id, Dictionary<string, byte[]> files, string? extraJson = null)
    {
        string folder = Path.Combine(_tempRoot, "packs", id);
        Directory.CreateDirectory(folder);
        string manifest = "{\"schema\":1,\"id\":\"" + id + "\",\"name\":\"Pack " + id + "\","
            + "\"version\":\"1.0.0\",\"author\":\"Tester\"," + (extraJson ?? string.Empty)
            + "\"dependencies\":[]}";
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);

        foreach (var (relative, bytes) in files)
        {
            string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        return folder;
    }

    [Fact]
    public void ResolveCharacterSprites_MissingPacksFolder_ReturnsBuiltInOnly()
    {
        var resolved = ModAssetService.ResolveCharacterSprites(MainWindow.CharacterSpriteUris, _tempRoot);

        Assert.Equal(6, resolved.Count);
        Assert.All(resolved, item =>
        {
            Assert.False(item.IsModFile);
            Assert.NotNull(item.BuiltInRelativeUri);
        });
    }

    [Fact]
    public void ResolveCharacterSprites_PackReplacesExistingAndAddsNew_IgnoresUnsupported()
    {
        CreatePack("main", new()
        {
            ["sprites/1.png"] = [1],
            ["sprites/2.jpg"] = [2],
            ["sprites/7.png"] = [3],
            ["sprites/custom_pose.bmp"] = [4],
            ["sprites/readme.txt"] = [5]
        });

        var resolved = ModAssetService.ResolveCharacterSprites(MainWindow.CharacterSpriteUris, _tempRoot);

        Assert.Equal(8, resolved.Count);
        string packSpriteDir = Path.Combine(_tempRoot, "packs", "main", "sprites");
        Assert.Equal(Path.Combine(packSpriteDir, "1.png"), resolved[0].FilePath);
        Assert.Equal(Path.Combine(packSpriteDir, "2.jpg"), resolved[1].FilePath);
        Assert.False(resolved[2].IsModFile);
        Assert.Equal("Assets/Sprites/Character/3.png", resolved[2].BuiltInRelativeUri);
        Assert.Equal(Path.Combine(packSpriteDir, "7.png"), resolved[6].FilePath);
        Assert.Equal(Path.Combine(packSpriteDir, "custom_pose.bmp"), resolved[7].FilePath);
    }

    [Fact]
    public void ResolveCharacterSprites_DisabledAndIncompatiblePacks_AreIgnored()
    {
        CreatePack("off", new() { ["sprites/1.png"] = [1] }, "\"enabled\":false,");
        CreatePack("old", new() { ["sprites/2.png"] = [2] }, "\"appMax\":\"1.0.0\",");

        var resolved = ModAssetService.ResolveCharacterSprites(MainWindow.CharacterSpriteUris, _tempRoot);

        Assert.All(resolved, item => Assert.False(item.IsModFile));
    }

    [Fact]
    public void ResolveSoundEffects_PackReplacesExistingAndAddsVariants_IgnoresUnsupported()
    {
        CreatePack("audio", new()
        {
            ["sounds/cmd_ok.wav"] = [1],
            ["sounds/cmd_ok_2.mp3"] = [2],
            ["sounds/cmd_ok_custom.wav"] = [3],
            ["sounds/notes.txt"] = [4]
        });

        var resolved = ModAssetService.ResolveSoundEffects(SoundService.BuiltInResourcePaths, _tempRoot);

        var cmdOkList = resolved[SoundEffect.CmdOk];
        Assert.Equal(5, cmdOkList.Count);
        string packSoundDir = Path.Combine(_tempRoot, "packs", "audio", "sounds");
        Assert.Equal(Path.Combine(packSoundDir, "cmd_ok.wav"), cmdOkList[0].FilePath);
        Assert.Equal(Path.Combine(packSoundDir, "cmd_ok_2.mp3"), cmdOkList[1].FilePath);
        Assert.False(cmdOkList[2].IsModFile);
        Assert.Equal(Path.Combine(packSoundDir, "cmd_ok_custom.wav"), cmdOkList[4].FilePath);
        Assert.All(resolved[SoundEffect.CmdError], s => Assert.False(s.IsModFile));
    }
}
