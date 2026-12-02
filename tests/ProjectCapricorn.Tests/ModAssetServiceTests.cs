using System;
using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ModAssetServiceTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        "ProjectCapricornModTests_" + Guid.NewGuid().ToString("N"));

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

    [Fact]
    public void ResolveCharacterSprites_MissingFolder_ReturnsBuiltInOnly()
    {
        string missingDir = Path.Combine(_tempRoot, "sprites");
        var resolved = ModAssetService.ResolveCharacterSprites(MainWindow.CharacterSpriteUris, missingDir);

        Assert.Equal(6, resolved.Count);
        Assert.All(resolved, item =>
        {
            Assert.False(item.IsModFile);
            Assert.NotNull(item.BuiltInRelativeUri);
        });
    }

    [Fact]
    public void ResolveCharacterSprites_ReplacesExistingAndAddsNew_IgnoresUnsupported()
    {
        string spritesDir = Path.Combine(_tempRoot, "sprites");
        Directory.CreateDirectory(spritesDir);
        string replaceOne = Path.Combine(spritesDir, "1.png");
        string replaceTwo = Path.Combine(spritesDir, "2.jpg");
        string addedSeven = Path.Combine(spritesDir, "7.png");
        string addedCustom = Path.Combine(spritesDir, "custom_pose.bmp");
        string ignoredTxt = Path.Combine(spritesDir, "readme.txt");

        File.WriteAllBytes(replaceOne, [1]);
        File.WriteAllBytes(replaceTwo, [2]);
        File.WriteAllBytes(addedSeven, [3]);
        File.WriteAllBytes(addedCustom, [4]);
        File.WriteAllText(ignoredTxt, "ignore");

        var resolved = ModAssetService.ResolveCharacterSprites(MainWindow.CharacterSpriteUris, spritesDir);

        Assert.Equal(8, resolved.Count);
        Assert.True(resolved[0].IsModFile);
        Assert.Equal(replaceOne, resolved[0].FilePath);
        Assert.Equal("Assets/Sprites/Character/1.png", resolved[0].BuiltInRelativeUri);

        Assert.True(resolved[1].IsModFile);
        Assert.Equal(replaceTwo, resolved[1].FilePath);

        Assert.False(resolved[2].IsModFile);
        Assert.Equal("Assets/Sprites/Character/3.png", resolved[2].BuiltInRelativeUri);

        Assert.True(resolved[6].IsModFile);
        Assert.Null(resolved[6].BuiltInRelativeUri);
        Assert.True(resolved[7].IsModFile);
        Assert.Null(resolved[7].BuiltInRelativeUri);
    }
}
