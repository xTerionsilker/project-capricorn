using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class ModPackServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "CapricornModPackTests_" + Guid.NewGuid().ToString("N"));

    public ModPackServiceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch { }
    }

    private string WritePack(
        string id,
        string version = "1.0.0",
        string? extraJson = null,
        Dictionary<string, byte[]>? assets = null,
        string? dependenciesJson = null)
    {
        string folder = Path.Combine(_root, "packs", id);
        Directory.CreateDirectory(folder);
        string manifest = "{\"schema\":1,\"id\":\"" + id + "\",\"name\":\"Пак " + id + "\","
            + "\"version\":\"" + version + "\",\"author\":\"Tester\","
            + (extraJson ?? string.Empty) + "\"dependencies\":"
            + (dependenciesJson ?? "[]") + "}";
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);

        foreach (var (relative, bytes) in assets ?? [])
        {
            string path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        return folder;
    }

    private string CreateZip(string fileName, Dictionary<string, byte[]> entries)
    {
        string path = Path.Combine(_root, fileName);
        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (var (name, bytes) in entries)
            {
                ZipArchiveEntry entry = archive.CreateEntry(name);
                using Stream stream = entry.Open();
                stream.Write(bytes);
            }
        }
        return path;
    }

    private static byte[] ManifestBytes(
        string id, string version = "1.0.0", string? extraJson = null,
        string? dependenciesJson = null) =>
        System.Text.Encoding.UTF8.GetBytes(
            "{\"schema\":1,\"id\":\"" + id + "\",\"name\":\"Пак " + id + "\","
            + "\"version\":\"" + version + "\",\"author\":\"Tester\","
            + (extraJson ?? string.Empty) + "\"dependencies\":"
            + (dependenciesJson ?? "[]") + "}");

    [Fact]
    public void ModManifestValidator_InvalidFields_ReturnsErrors()
    {
        var manifest = new ModManifest
        {
            Schema = 2, Id = "../bad", Name = "Bad", Version = "x", Author = "",
            Preview = "../secret.png"
        };

        IReadOnlyList<string> errors = ModManifestValidator.Validate(manifest);
        Assert.Contains(errors, e => e.Contains("формата"));

        Assert.Contains(errors, e => e.Contains("идентификатор"));
        Assert.Contains(errors, e => e.Contains("автор"));
        Assert.Contains(errors, e => e.Contains("версия"));
        Assert.Contains(errors, e => e.Contains("превью"));
    }

    [Fact]
    public void ModVersion_PrereleaseIsOlderThanReleaseAndParsesBuildSuffix()
    {
        Assert.True(ModVersion.TryParse("1.9.0-release", out ModVersion release));
        Assert.True(ModVersion.TryParse("1.9.0-alpha.1", out ModVersion alpha));
        Assert.True(release.CompareTo(alpha) > 0);
        Assert.True(ModVersion.TryParse("1.9.0+build5", out ModVersion build));
        Assert.Equal(release, build);
        Assert.False(ModVersion.TryParse("1.two.0", out _));
    }

    [Fact]
    public void LoadCatalog_VersionRangeAndDisabledFlag_AreRespected()
    {
        WritePack("good");
        WritePack("old", extraJson: "\"appMax\":\"1.8.0\",");
        WritePack("future", extraJson: "\"appMin\":\"99.0.0\",");
        WritePack("off", extraJson: "\"enabled\":false,");

        var packs = ModAssetService.LoadCatalog(_root).Packs.ToDictionary(p => p.Id);
        Assert.Equal(ModPackStatus.Compatible, packs["good"].Status);
        Assert.Equal(ModPackStatus.IncompatibleVersion, packs["old"].Status);
        Assert.Equal(ModPackStatus.IncompatibleVersion, packs["future"].Status);
        Assert.Equal(ModPackStatus.Disabled, packs["off"].Status);
    }

    [Fact]
    public void LoadCatalog_DependenciesDefineOrderAndMissingBlocksPack()
    {
        WritePack("base", assets: new() { ["sprites/1.png"] = [1] });
        WritePack("top",
            assets: new() { ["sprites/1.png"] = [2] },
            dependenciesJson: "[{\"id\":\"base\",\"minVersion\":\"1.0.0\"}]");
        WritePack("orphan", dependenciesJson: "[{\"id\":\"absent\"}]");

        var packs = ModAssetService.LoadCatalog(_root).Packs.ToDictionary(p => p.Id);
        Assert.Equal(ModPackStatus.MissingDependency, packs["orphan"].Status);
        Assert.True(packs["top"].LoadOrder > packs["base"].LoadOrder);

        var resolved = ModAssetService.ResolveCharacterSprites(
            MainWindow.CharacterSpriteUris, _root);

        Assert.Equal(Path.Combine(_root, "packs", "top", "sprites", "1.png"), resolved[0].FilePath);
    }

    [Fact]
    public void LoadCatalog_CircularDependency_IsDetected()
    {
        WritePack("a", dependenciesJson: "[{\"id\":\"b\"}]");
        WritePack("b", dependenciesJson: "[{\"id\":\"a\"}]");

        var packs = ModAssetService.LoadCatalog(_root).Packs.ToDictionary(p => p.Id);
        Assert.Equal(ModPackStatus.CircularDependency, packs["a"].Status);
        Assert.Equal(ModPackStatus.CircularDependency, packs["b"].Status);
    }

    [Fact]
    public void SetModEnabled_PersistsFlagAndChangesStatus()
    {
        WritePack("toggle");
        Assert.True(ModAssetService.SetModEnabled("toggle", false, _root));
        Assert.Equal(ModPackStatus.Disabled,
            ModAssetService.LoadCatalog(_root).Packs.Single().Status);
        Assert.True(ModAssetService.SetModEnabled("toggle", true, _root));
        Assert.Equal(ModPackStatus.Compatible,
            ModAssetService.LoadCatalog(_root).Packs.Single().Status);
    }

    [Fact]
    public void ImportPackages_SinglePack_ExtractsAssetsAndIsResolved()
    {
        string zip = CreateZip("pack.zip", new()
        {
            ["manifest.json"] = ManifestBytes("imported"),
            ["sprites/1.png"] = [7],
            ["sounds/cmd_ok.wav"] = [8]
        });

        ModPackageResult result = ModAssetService.ImportPackages(zip, _root);
        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Equal(["imported"], result.PackIds);
        Assert.True(File.Exists(Path.Combine(_root, "packs", "imported", "sprites", "1.png")));

        var resolved = ModAssetService.ResolveCharacterSprites(
            MainWindow.CharacterSpriteUris, modsRootFolder: _root);
        Assert.Equal(Path.Combine(_root, "packs", "imported", "sprites", "1.png"), resolved[0].FilePath);
    }

    [Fact]
    public void ImportPackages_ZipSlipAndIncompatibleManifest_AreRejected()
    {
        string unsafeZip = CreateZip("evil.zip", new()
        {
            ["manifest.json"] = ManifestBytes("evil"),
            ["../escape.txt"] = [1]
        });
        ModPackageResult unsafeResult = ModAssetService.ImportPackages(unsafeZip, _root);
        Assert.False(unsafeResult.Success);
        Assert.Contains(unsafeResult.Errors, e => e.Contains("безопасный"));
        Assert.False(File.Exists(Path.Combine(_root, "escape.txt")));

        string oldZip = CreateZip("old.zip", new()
        {
            ["manifest.json"] = ManifestBytes("oldpack", extraJson: "\"appMax\":\"1.0.0\",")
        });
        ModPackageResult oldResult = ModAssetService.ImportPackages(oldZip, _root);
        Assert.False(oldResult.Success);
        Assert.Contains(oldResult.Errors, e => e.Contains("Совместимо"));
    }

    [Fact]
    public void ExportPackages_RoundTrip_PreservesMultiplePacks()
    {
        WritePack("one", assets: new() { ["sprites/7.png"] = [1] });
        WritePack("two",
            assets: new() { ["sounds/cmd_ok.wav"] = [2] },
            dependenciesJson: "[{\"id\":\"one\"}]");
        string zip = Path.Combine(_root, "export.zip");

        ModPackageResult exported = ModAssetService.ExportPackages(["one", "two"], zip, _root);
        Assert.True(exported.Success, string.Join("; ", exported.Errors));
        Directory.Delete(Path.Combine(_root, "packs"), recursive: true);

        ModPackageResult imported = ModAssetService.ImportPackages(zip, _root);
        Assert.True(imported.Success, string.Join("; ", imported.Errors));
        Assert.Equal(2, imported.PackIds.Count);
        Assert.Equal(ModPackStatus.Compatible,
            ModAssetService.LoadCatalog(_root).Packs.Single(p => p.Id == "two").Status);
        Assert.True(File.Exists(Path.Combine(_root, "packs", "one", "sprites", "7.png")));
    }

    [Fact]
    public void LoadCatalog_DisabledDependency_ReportsSpecificIssue()
    {
        WritePack("dep", extraJson: "\"enabled\":false,");
        WritePack("user", dependenciesJson: "[{\"id\":\"dep\"}]");

        ModPackInfo pack = ModAssetService.LoadCatalog(_root).Packs.Single(p => p.Id == "user");
        Assert.Equal(ModPackStatus.MissingDependency, pack.Status);
        Assert.Contains(pack.Issues, issue => issue.Contains("отключена"));
    }
}
