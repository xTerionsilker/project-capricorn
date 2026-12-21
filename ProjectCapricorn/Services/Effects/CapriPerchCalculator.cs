using System;
using System.Collections.Generic;
using System.Windows;

namespace ProjectCapricorn.Services;

// Поза Капри для посадки на верх окна: индекс спрайта (CharacterSpriteUris)
// и замеренные по альфе-силуэту доли картинки — линия контакта с гребнем окна
// и горизонтальный охват силуэта.
public sealed record CapriPerchPose(
    int SpriteIndex,
    double ContactBottomFraction,
    double BoundsLeftFraction,
    double BoundsRightFraction,
    double VisibleBottomFraction);

public static class CapriPerchCalculator
{
    // Сидят: спрайты 1 и 4 (таз/бёдра на гребне, ноги/рука свисают с фронта ниже линии контакта);
    // лежат: спрайты 2 и 5 (горизонтальное тело на линии контакта).
    // Контакт — не самая нижняя точка силуэта, а опорная линия тела (проверено композитами спрайт+гребень).
    public static readonly CapriPerchPose SitSprite1 = new(0, 0.60, 0.11, 0.90, 1.00);
    public static readonly CapriPerchPose LieSprite2 = new(1, 0.76, 0.00, 0.95, 0.87);
    public static readonly CapriPerchPose SitSprite4 = new(3, 0.69, 0.02, 0.95, 0.99);
    public static readonly CapriPerchPose LieSprite5 = new(4, 0.74, 0.02, 0.94, 0.87);

    // Погружение опорной линии под гребень: силуэт гарантированно перекрывает край окна без щели.
    public const double SinkFraction = 0.035;

    public static readonly IReadOnlyList<CapriPerchPose> Poses = [SitSprite1, LieSprite2, SitSprite4, LieSprite5];

    public static bool TryCalculate(PerchSurfaceGeometry geometry, double size, double padding,
        CapriPerchPose pose, double fraction, out PerchPlacement placement)
    {
        placement = default;
        var (surface, work, edge, kind) = geometry;
        if (!(size > 0 && padding >= 0 && surface.Width > 0 && surface.Height > 0
            && work.Width > 0 && work.Height > 0 && double.IsFinite(size + padding + fraction))) return false;

        bool vertical = edge is PerchEdge.Left or PerchEdge.Right;
        bool reversed = edge is PerchEdge.Left or PerchEdge.Bottom;
        double start = vertical ? surface.Top : surface.Left;
        double end = vertical ? surface.Bottom : surface.Right;
        double margin = Math.Max(8, size * 0.04);
        double low = Math.Max((vertical ? work.Top : work.Left) + padding,
            start + margin - size * (reversed ? 1 - pose.BoundsRightFraction : pose.BoundsLeftFraction));
        double high = Math.Min((vertical ? work.Bottom : work.Right) - padding - size,
            end - margin - size * (reversed ? 1 - pose.BoundsLeftFraction : pose.BoundsRightFraction));
        if (high < low) return false;

        double along = low + (high - low) * Math.Clamp(fraction, 0, 1);
        bool bar = kind == PerchSurfaceKind.Taskbar;
        double contact = size * (pose.ContactBottomFraction - SinkFraction);
        if (bar)
        {
            // Оставляем запас на покачивание и ауру. На тонкой панели
            // поднимаем опору ровно настолько, чтобы не обрезать силуэт.
            double depth = vertical ? surface.Width : surface.Height;
            double clearance = 10 + size * 0.02;
            if (depth < clearance + size * SinkFraction) return false;
            contact = Math.Max(contact, size * pose.VisibleBottomFraction + clearance - depth);
        }
        var (line, angle) = edge switch
        {
            PerchEdge.Top => (surface.Top, 0),
            PerchEdge.Bottom => (surface.Bottom, 180),
            PerchEdge.Left => (surface.Left, -90),
            PerchEdge.Right => (surface.Right, 90),
            _ => throw new ArgumentOutOfRangeException(nameof(geometry))
        };
        bool positive = edge is PerchEdge.Bottom or PerchEdge.Right;
        double across = line - (positive ? size - contact : contact);
        var sprite = vertical ? new Rect(across, along, size, size) : new Rect(along, across, size, size);
        var frame = Rect.Inflate(sprite, padding, padding);
        if (bar)
        {
            // Только прозрачная часть рамки со стороны панели может выйти за монитор.
            double available = positive ? (vertical ? work.Right : work.Bottom) - line
                                        : line - (vertical ? work.Left : work.Top);
            if (available < contact + padding) return false;
        }
        else if (!work.Contains(frame)) return false;
        placement = new(frame, angle, line);
        return true;
    }
}

public enum PerchEdge { Top, Bottom, Left, Right }
public enum PerchSurfaceKind { Window, Taskbar }
public readonly record struct PerchSurfaceGeometry(Rect Surface, Rect Work, PerchEdge Edge, PerchSurfaceKind Kind);
public readonly record struct PerchPlacement(Rect Frame, int Angle, double ContactLine);
