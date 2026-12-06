using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ProjectCapricorn.Models;

/// <summary>Зависимость мод-пака от другого пака с минимальной версией.</summary>
public sealed record ModDependency(string Id, string? MinVersion);

/// <summary>Описание мод-пака из файла manifest.json.</summary>
public sealed class ModManifest
{
    /// <summary>Поддерживаемая версия формата манифеста.</summary>
    public const int CurrentSchema = 1;

    [JsonPropertyName("schema")]
    public int Schema { get; set; } = CurrentSchema;

    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("author")]
    public string Author { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("preview")]
    public string? Preview { get; set; }

    [JsonPropertyName("appMin")]
    public string? AppMin { get; set; }

    [JsonPropertyName("appMax")]
    public string? AppMax { get; set; }

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("dependencies")]
    public List<ModDependency> Dependencies { get; set; } = [];
}
