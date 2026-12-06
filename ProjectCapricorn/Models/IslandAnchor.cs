namespace ProjectCapricorn.Models;

public enum IslandAnchor
{
    TopLeft = 0,

    TopCenter = 1,

    TopRight = 2,

    RightCenter = 3,

    BottomRight = 4,

    BottomCenter = 5,

    BottomLeft = 6,

    LeftCenter = 7
}

public static class IslandAnchorInfo
{
    public static readonly IReadOnlyList<IslandAnchor> All = Enum.GetValues<IslandAnchor>();

    public static string GetLabel(IslandAnchor anchor) => anchor switch
    {
        IslandAnchor.TopLeft => "Верхний левый угол",
        IslandAnchor.TopCenter => "Верхний центр",
        IslandAnchor.TopRight => "Верхний правый угол",
        IslandAnchor.RightCenter => "Правый центр",
        IslandAnchor.BottomRight => "Нижний правый угол",
        IslandAnchor.BottomCenter => "Нижний центр",
        IslandAnchor.BottomLeft => "Нижний левый угол",
        IslandAnchor.LeftCenter => "Левый центр",
        _ => throw new ArgumentOutOfRangeException(nameof(anchor), anchor, "Неизвестная точка крепления островка.")
    };
}

public readonly record struct IslandAnchors(
    IslandAnchor Music,
    IslandAnchor Battery,
    IslandAnchor Performance)
{
    public static IslandAnchors FromSettings(AppSettings settings) => new(
        settings.MusicIslandAnchor,
        settings.BatteryIslandAnchor,
        settings.PerformanceIslandAnchor);
}
