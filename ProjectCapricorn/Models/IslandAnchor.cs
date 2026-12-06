namespace ProjectCapricorn.Models;

/// <summary>Точка крепления HUD-островка к рабочей области монитора.</summary>
public enum IslandAnchor
{
    /// <summary>Верхний левый угол.</summary>
    TopLeft = 0,

    /// <summary>Середина верхней стороны.</summary>
    TopCenter = 1,

    /// <summary>Верхний правый угол.</summary>
    TopRight = 2,

    /// <summary>Середина правой стороны.</summary>
    RightCenter = 3,

    /// <summary>Нижний правый угол.</summary>
    BottomRight = 4,

    /// <summary>Середина нижней стороны.</summary>
    BottomCenter = 5,

    /// <summary>Нижний левый угол.</summary>
    BottomLeft = 6,

    /// <summary>Середина левой стороны.</summary>
    LeftCenter = 7
}

/// <summary>Метаданные точек крепления для элементарных элементов UI.</summary>
public static class IslandAnchorInfo
{
    /// <summary>Все точки крепления в порядке обхода по часовой стрелке.</summary>
    public static readonly IReadOnlyList<IslandAnchor> All = Enum.GetValues<IslandAnchor>();

    /// <summary>Возвращает подпись точки крепления для настроек.</summary>
    /// <param name="anchor">Точка крепления.</param>
    /// <returns>Человекочитаемое название на русском языке.</returns>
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

/// <summary>Независимые точки крепления для трёх HUD-островков.</summary>
/// <param name="Music">Музыкальный островок.</param>
/// <param name="Battery">Островок заряда Bluetooth-устройств.</param>
/// <param name="Performance">Островок телеметрии.</param>
public readonly record struct IslandAnchors(
    IslandAnchor Music,
    IslandAnchor Battery,
    IslandAnchor Performance)
{
    /// <summary>Создает расположение островков из сохраненных настроек.</summary>
    /// <param name="settings">Настройки приложения.</param>
    /// <returns>Точки крепления каждого островка.</returns>
    public static IslandAnchors FromSettings(AppSettings settings) => new(
        settings.MusicIslandAnchor,
        settings.BatteryIslandAnchor,
        settings.PerformanceIslandAnchor);
}
