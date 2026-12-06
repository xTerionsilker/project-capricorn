using System.Collections.Generic;

namespace ProjectCapricorn.Models;

/// <summary>Состояние мод-пака относительно текущей версии приложения и окружения.</summary>
public enum ModPackStatus
{
    Compatible,
    Disabled,
    IncompatibleVersion,
    MissingDependency,
    CircularDependency,
    InvalidManifest
}

/// <summary>Установленный мод-пак с результатом проверки совместимости.</summary>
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

    /// <summary>Можно ли использовать ассеты пака при текущей загрузке.</summary>
    public bool IsActive => Status == ModPackStatus.Compatible;

    public string DisplayName => string.IsNullOrWhiteSpace(Manifest.Name) ? Id : Manifest.Name;
}

/// <summary>Снимок всех найденных мод-паков и ошибок их обнаружения.</summary>
public sealed record ModCatalog(
    IReadOnlyList<ModPackInfo> Packs,
    IReadOnlyList<string> Errors)
{
    public static ModCatalog Empty { get; } = new([], []);
}
