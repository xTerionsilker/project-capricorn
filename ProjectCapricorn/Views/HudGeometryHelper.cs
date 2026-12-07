using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ProjectCapricorn.Views;

internal static class HudGeometryHelper
{
    public static void ApplyChamfer(
        Path frame,
        UIElement clipTarget,
        double width,
        double height,
        double chamferSize)
    {
        double c = Math.Min(chamferSize, Math.Min(width, height) / 2.0);
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(c, 0), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(width, 0), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(width, height - c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(width - c, height), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, height), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(0, c), isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();

        frame.Data = geometry;
        clipTarget.Clip = geometry;
    }

    public static void ApplyIslandChrome(
        Path frame,
        UIElement clipTarget,
        Path topLeftBracket,
        Path bottomRightBracket,
        double width,
        double height,
        double chamferSize)
    {
        ApplyChamfer(frame, clipTarget, width, height, chamferSize);
        ApplyCornerBrackets(topLeftBracket, bottomRightBracket, width, height, chamferSize);
    }

    public static void ApplyCornerBrackets(
        Path topLeftBracket,
        Path bottomRightBracket,
        double width,
        double height,
        double chamferSize,
        double legLength = 10.0)
    {
        double c = Math.Min(chamferSize, Math.Min(width, height) / 2.0);

        var tl = new StreamGeometry();
        using (StreamGeometryContext ctx = tl.Open())
        {
            ctx.BeginFigure(new Point(0, c + legLength), isFilled: false, isClosed: false);
            ctx.LineTo(new Point(0, c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(c, 0), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(c + legLength, 0), isStroked: true, isSmoothJoin: false);
        }
        tl.Freeze();
        topLeftBracket.Data = tl;

        var br = new StreamGeometry();
        using (StreamGeometryContext ctx = br.Open())
        {
            ctx.BeginFigure(new Point(width - c - legLength, height), isFilled: false, isClosed: false);
            ctx.LineTo(new Point(width - c, height), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(width, height - c), isStroked: true, isSmoothJoin: false);
            ctx.LineTo(new Point(width, height - c - legLength), isStroked: true, isSmoothJoin: false);
        }
        br.Freeze();
        bottomRightBracket.Data = br;
    }
}
