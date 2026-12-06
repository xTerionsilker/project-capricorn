using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>Состояние одногоостровка для расстановки в рейке.</summary>
public sealed record IslandLayoutItem(string Key, double Width, double Height, bool Visible);

/// <summary>Итоговая позиция островка в аппаратно-независимых единицах.</summary>
public readonly record struct IslandPlacement(string Key, double Left, double Top, double Width, double Height);

/// <summary>
/// Чистая раскладка островков единой колонкой у правого края рабочей области монитора.
/// Модули не пересекаются: каждый следующий начинается после предыдущего с зазором.
/// </summary>
public static class IslandLayoutCalculator
{
    public static IReadOnlyList<IslandPlacement> Arrange(
        IReadOnlyList<IslandLayoutItem> items,
        ScreenBounds workArea,
        double rightMargin,
        double topMargin,
        double gap)
    {
        var result = new List<IslandPlacement>();
        if (items is null || items.Count == 0 || workArea.Width <= 0 || workArea.Height <= 0)
        {
            return result;
        }

        var visible = items.Where(i => i.Visible && i.Width > 0 && i.Height > 0).ToList();
        if (visible.Count == 0) return result;

        double currentGap = Math.Max(0.0, gap);
        double totalHeight = visible.Sum(i => i.Height) + currentGap * (visible.Count - 1);
        double usableHeight = Math.Max(0.0, workArea.Height - Math.Max(0.0, topMargin) * 2.0);

        double top = workArea.Top + Math.Max(0.0, topMargin);
        if (totalHeight > usableHeight)
        {
            double deficit = totalHeight - usableHeight;
            double gapBudget = currentGap * (visible.Count - 1);
            double gapCut = Math.Min(deficit, gapBudget);
            if (visible.Count > 1) currentGap -= gapCut / (visible.Count - 1);
            deficit -= gapCut;
            top = Math.Max(workArea.Top, top - deficit);
        }

        double right = workArea.Left + workArea.Width - Math.Max(0.0, rightMargin);
        foreach (var item in visible)
        {
            double width = Math.Min(item.Width, workArea.Width);
            result.Add(new IslandPlacement(item.Key, right - width, top, width, item.Height));
            top += item.Height + currentGap;
        }

        return result;
    }
}
