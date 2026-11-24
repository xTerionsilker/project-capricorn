using ProjectCapricorn;
using Xunit;

namespace ProjectCapricorn.Tests;

public class CharacterVisualsTests
{
    [Fact]
    public void CharacterSpriteUris_ContainsSixSprites()
    {
        Assert.Equal(6, MainWindow.CharacterSpriteUris.Length);
        for (int i = 1; i <= 6; i++)
        {
            Assert.Contains($"Assets/Sprites/Character/{i}.png", MainWindow.CharacterSpriteUris);
        }
    }

    [Fact]
    public void PaletteBrushes_ContainsFiveStandardProjectColors()
    {
        Assert.Equal(5, MainWindow.PaletteBrushes.Length);
        foreach (var brush in MainWindow.PaletteBrushes)
        {
            Assert.True(brush.IsFrozen);
        }
    }

    [Fact]
    public void AuraColorBrushes_ContainsFourAuraColors()
    {
        Assert.Equal(4, MainWindow.AuraColorBrushes.Length);
        foreach (var brush in MainWindow.AuraColorBrushes)
        {
            Assert.True(brush.IsFrozen);
        }
    }

    [Fact]
    public void CharacterSpriteUris_ExistInAssemblyResources()
    {
        var assembly = typeof(MainWindow).Assembly;
        using var stream = assembly.GetManifestResourceStream("ProjectCapricorn.g.resources");
        Assert.NotNull(stream);

        using var reader = new System.Resources.ResourceReader(stream);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in reader)
        {
            if (entry.Key is string key) keys.Add(key);
        }

        foreach (string relativeUri in MainWindow.CharacterSpriteUris)
        {
            Assert.Contains(relativeUri, keys);
        }
    }
}
