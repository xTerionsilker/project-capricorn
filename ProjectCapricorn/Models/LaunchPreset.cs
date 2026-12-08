namespace ProjectCapricorn.Models;

public sealed class LaunchPreset
{
    public string Name { get; set; } = string.Empty;
    public List<string> Applications { get; set; } = [];
}
