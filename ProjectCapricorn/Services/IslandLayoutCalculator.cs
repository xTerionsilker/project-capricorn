using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>Состояние одного островка для расстановки.</summary>
/// <param name="Key">Ключ островка.</param>
/// <param name="Width">Ширина островка в аппаратно-независимых единицах.</param>
/// <param name="Height">Высота островка в аппаратно-независимых единицах.</param>
/// <param name="Visible">Видимость островка.</param>
/// <param name="Anchor">Точка крепления к рабочей области монитора.</param>
public sealed record IslandLayoutItem(
    string Key,
    double Width,
    double Height,
    bool Visible,
    IslandAnchor Anchor = IslandAnchor.TopRight);

/// <summary>Итоговая позиция островка в аппаратно-независимых единицах.</summary>
/// <param name="Key">Ключ островка.</param>
/// <param name="Left">Левая граница.</param>
/// <param name="Top">Верхняя граница.</param>
/// <param name="Width">Ширина.</param>
/// <param name="Height">Высота.</param>
public readonly record struct IslandPlacement(string Key, double Left, double Top, double Width, double Height);

/// <summary>
/// Чистая раскладка островков по восьми точкам крепления рабочей области монитора.
/// Островки с одинаковой точкой укладываются в колонку с зазором и не пересекаются;
/// колонки с разных точек при необходимости сдвигаются относительно друг друга.
/// </summary>
public static class IslandLayoutCalculator
{
    private enum HorizontalSlot { Left, Center, Right }

    private enum VerticalFlow { FromTop, Center, FromBottom }

    private sealed record LayoutGroup(IslandAnchor Anchor, VerticalFlow Flow, List<IslandPlacement> Placements);

    /// <summary>Раскладывает видимые островки по их точкам крепления.</summary>
    /// <param name="items">Островки с размерами и точками крепления.</param>
    /// <param name="workArea">Рабочая область монитора.</param>
    /// <param name="rightMargin">Горизонтальный отступ от края рабочей области.</param>
    /// <param name="topMargin">Вертикальный отступ от края рабочей области.</param>
    /// <param name="gap">Зазор между островками одной точки крепления.</param>
    /// <returns>Позиции в порядке следования входных островков.</returns>
    public static IReadOnlyList<IslandPlacement> Arrange(
        IReadOnlyList<IslandLayoutItem> items,
        ScreenBounds workArea,
        double rightMargin,
        double topMargin,
        double gap)
    {
        if (items is null || items.Count == 0 || workArea.Width <= 0 || workArea.Height <= 0)
        {
            return [];
        }

        var visible = items
            .Where(i => i.Visible && i.Width > 0 && i.Height > 0)
            .Select(i => i with { Anchor = Enum.IsDefined(i.Anchor) ? i.Anchor : IslandAnchor.TopRight })
            .ToList();
        if (visible.Count == 0) return [];

        double horizontalMargin = Math.Max(0.0, rightMargin);
        double verticalMargin = Math.Max(0.0, topMargin);
        double maxWidth = Math.Max(0.0, workArea.Width - horizontalMargin * 2.0);
        double usableHeight = Math.Max(0.0, workArea.Height - verticalMargin * 2.0);

        var groups = visible
            .GroupBy(i => i.Anchor)
            .Select(g => ArrangeGroup(
                g.ToList(), g.Key, workArea, horizontalMargin, verticalMargin,
                Math.Max(0.0, gap), maxWidth, usableHeight))
            .ToList();

        ResolveCrossGroupOverlaps(groups, workArea, Math.Max(0.0, gap));

        var byKey = new Dictionary<string, IslandPlacement>(StringComparer.Ordinal);
        foreach (IslandPlacement placement in groups.SelectMany(g => g.Placements))
        {
            byKey[placement.Key] = placement;
        }

        return visible.Select(i => byKey[i.Key]).ToList();
    }

    private static LayoutGroup ArrangeGroup(
        IReadOnlyList<IslandLayoutItem> items,
        IslandAnchor anchor,
        ScreenBounds workArea,
        double horizontalMargin,
        double verticalMargin,
        double gap,
        double maxWidth,
        double usableHeight)
    {
        (HorizontalSlot slot, VerticalFlow flow) = Resolve(anchor);
        double gapBudget = gap * (items.Count - 1);
        double totalHeight = items.Sum(i => i.Height) + gapBudget;

        if (totalHeight > usableHeight && items.Count > 1)
        {
            double gapCut = Math.Min(totalHeight - usableHeight, gapBudget);
            gap -= gapCut / (items.Count - 1);
            totalHeight -= gapCut;
        }

        double startTop = flow switch
        {
            VerticalFlow.FromTop => workArea.Top + verticalMargin,
            VerticalFlow.FromBottom => workArea.Top + workArea.Height - verticalMargin - totalHeight,
            _ => workArea.Top + (workArea.Height - totalHeight) / 2.0
        };
        double maxStart = workArea.Top + Math.Max(0.0, workArea.Height - totalHeight);
        startTop = Math.Clamp(startTop, workArea.Top, maxStart);

        var placements = new List<IslandPlacement>(items.Count);
        double top = startTop;
        foreach (IslandLayoutItem item in items)
        {
            double width = Math.Min(item.Width, maxWidth);
            double left = slot switch
            {
                HorizontalSlot.Left => workArea.Left + horizontalMargin,
                HorizontalSlot.Right => workArea.Left + workArea.Width - horizontalMargin - width,
                _ => workArea.Left + (workArea.Width - width) / 2.0
            };
            placements.Add(new IslandPlacement(item.Key, left, top, width, item.Height));
            top += item.Height + gap;
        }

        return new LayoutGroup(anchor, flow, placements);
    }

    private static (HorizontalSlot Slot, VerticalFlow Flow) Resolve(IslandAnchor anchor) => anchor switch
    {
        IslandAnchor.TopLeft => (HorizontalSlot.Left, VerticalFlow.FromTop),
        IslandAnchor.TopCenter => (HorizontalSlot.Center, VerticalFlow.FromTop),
        IslandAnchor.TopRight => (HorizontalSlot.Right, VerticalFlow.FromTop),
        IslandAnchor.RightCenter => (HorizontalSlot.Right, VerticalFlow.Center),
        IslandAnchor.BottomRight => (HorizontalSlot.Right, VerticalFlow.FromBottom),
        IslandAnchor.BottomCenter => (HorizontalSlot.Center, VerticalFlow.FromBottom),
        IslandAnchor.BottomLeft => (HorizontalSlot.Left, VerticalFlow.FromBottom),
        IslandAnchor.LeftCenter => (HorizontalSlot.Left, VerticalFlow.Center),
        _ => (HorizontalSlot.Right, VerticalFlow.FromTop)
    };

    private static void ResolveCrossGroupOverlaps(List<LayoutGroup> groups, ScreenBounds workArea, double gap)
    {
        for (int i = 1; i < groups.Count; i++)
        {
            LayoutGroup current = groups[i];
            for (int attempt = 0; attempt < groups.Count; attempt++)
            {
                LayoutGroup? hit = groups.Take(i).FirstOrDefault(g => Intersects(current, g));
                if (hit is null) break;

                (_, double top, _, double bottom) = Bounds(current);
                double needed = RequiredShift(current, hit, gap);
                bool preferDown = current.Flow != VerticalFlow.FromBottom;
                double roomDown = workArea.Top + workArea.Height - bottom;
                double roomUp = top - workArea.Top;
                double shift = preferDown ? Math.Min(needed, roomDown) : -Math.Min(needed, roomUp);
                if (Math.Abs(shift) < 0.001)
                {
                    shift = preferDown ? -Math.Min(needed, roomUp) : Math.Min(needed, roomDown);
                }
                if (Math.Abs(shift) < 0.001) break;

                Move(current, shift);
            }
        }
    }

    private static double RequiredShift(LayoutGroup current, LayoutGroup other, double gap)
    {
        (_, _, _, double currentBottom) = Bounds(current);
        (_, double otherTop, double otherBottom, _) = Bounds(other);
        double distance = current.Flow == VerticalFlow.FromBottom
            ? currentBottom - otherTop + gap
            : otherBottom - Bounds(current).Top + gap;
        return Math.Max(0.0, distance);
    }

    private static bool Intersects(LayoutGroup a, LayoutGroup b)
    {
        (double al, double at, double ar, double ab) = Bounds(a);
        (double bl, double bt, double br, double bb) = Bounds(b);
        return al < br && bl < ar && at < bb && bt < ab;
    }

    private static (double Left, double Top, double Right, double Bottom) Bounds(LayoutGroup group) =>
        (group.Placements.Min(p => p.Left),
         group.Placements.Min(p => p.Top),
         group.Placements.Max(p => p.Left + p.Width),
         group.Placements.Max(p => p.Top + p.Height));

    private static void Move(LayoutGroup group, double delta)
    {
        for (int i = 0; i < group.Placements.Count; i++)
        {
            IslandPlacement placement = group.Placements[i];
            group.Placements[i] = placement with { Top = placement.Top + delta };
        }
    }
}
