using System.Collections.Generic;

namespace ProjectCapricorn.Models;

public enum ModPackStatus
{
    Compatible,
    Disabled,
    IncompatibleVersion,
    MissingDependency,
    CircularDependency,
    InvalidManifest
}

public sealed class ModPackInfo(
    string id, string folderPath, ModManifest manifest,
    ModPackStatus status, IReadOnlyList<string> issues)
{
    public string Id { get; } = id;
    public string FolderPath { get; } = folderPath;
    public ModManifest Manifest { get; } = manifest;
    public ModPackStatus Status { get; set; } = status;
    public IReadOnlyList<string> Issues { get; set; } = issues;
    public int LoadOrder { get; set; }

    public bool IsActive => Status == ModPackStatus.Compatible;

    public string DisplayName => string.IsNullOrWhiteSpace(Manifest.Name) ? Id : Manifest.Name;
}

public sealed record ModCatalog(
    IReadOnlyList<ModPackInfo> Packs,
    IReadOnlyList<string> Errors)
{
    public static ModCatalog Empty { get; } = new([], []);
}
