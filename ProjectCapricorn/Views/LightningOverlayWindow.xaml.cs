using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ProjectCapricorn.Constants;

namespace ProjectCapricorn.Views;

public partial class LightningOverlayWindow : Window
{
    private static SolidColorBrush RedBrush => CapriPalette.HazardRed;
    private static SolidColorBrush WhiteBrush => CapriPalette.GhostWhite;
    private static SolidColorBrush BlueBrush => CapriPalette.ElectricBlue;
    private static SolidColorBrush GreenBrush => CapriPalette.NeonGreen;
    private static readonly DoubleCollection LeaderDashArray = new([6, 4]);
    private readonly Random _rand = new();

    static LightningOverlayWindow() => LeaderDashArray.Freeze();

    public LightningOverlayWindow(Rect? targetBounds = null)
    {
        InitializeComponent();
        var work = targetBounds ?? SystemParameters.WorkArea;
        Left = work.Left;
        Top = work.Top;
        Width = work.Width;
        Height = work.Height;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ProjectCapricorn.Services.WindowClickThroughHelper.HideFromTaskSwitcher(this);
        ProjectCapricorn.Services.WindowClickThroughHelper.EnableClickThrough(this);
    }

    public static void Strike(Point from, Point to, int durationMs = 320, Action? onCompleted = null, Rect? targetBounds = null)
    {
        StrikeCinematic(from, to, showLockOnReticle: false, preStrikeMs: 0, strikeMs: durationMs, onCompleted: onCompleted, targetBounds: targetBounds);
    }

    /// <summary>
    /// Запускает многофазную кинематографичную сцену молнии с опциональным прицелом наведения и ударной волной.
    /// </summary>
    public static void StrikeCinematic(
        Point from,
        Point to,
        bool showLockOnReticle,
        int preStrikeMs = 0,
        int strikeMs = 340,
        double shockwaveRadius = 120,
        Point? shockwaveOrigin = null,
        Action? onStrikeStart = null,
        Action? onCompleted = null,
        Rect? targetBounds = null)
    {
        var overlay = new LightningOverlayWindow(targetBounds);
        overlay.Show();
        overlay.RenderCinematicSequence(
            from,
            to,
            showLockOnReticle,
            preStrikeMs,
            strikeMs,
            shockwaveRadius,
            shockwaveOrigin ?? to,
            onStrikeStart,
            onCompleted);
    }

    private void RenderCinematicSequence(
        Point from,
        Point to,
        bool showLockOnReticle,
        int preStrikeMs,
        int strikeMs,
        double shockwaveRadius,
        Point shockwaveOrigin,
        Action? onStrikeStart,
        Action? onCompleted)
    {
        Point p1 = new(from.X - Left, from.Y - Top);
        Point p2 = new(to.X - Left, to.Y - Top);
        Point waveCenter = new(shockwaveOrigin.X - Left, shockwaveOrigin.Y - Top);

        int totalMs = preStrikeMs + strikeMs;
        int elapsedMs = 0;
        const int frameInterval = 32;
        bool strikeStarted = false;

        void DrawFrame()
        {
            OverlayCanvas.Children.Clear();

            if (elapsedMs < preStrikeMs)
            {
                double progress = preStrikeMs > 0 ? (double)elapsedMs / preStrikeMs : 1.0;
                if (showLockOnReticle)
                {
                    DrawLockOnReticle(p2, shockwaveRadius, progress);
                }
                DrawLeaderLine(p1, p2, progress);
                return;
            }

            if (!strikeStarted)
            {
                strikeStarted = true;
                onStrikeStart?.Invoke();
            }

            int strikeElapsed = elapsedMs - preStrikeMs;
            double strikeProgress = strikeMs > 0 ? Math.Clamp((double)strikeElapsed / strikeMs, 0.0, 1.0) : 1.0;

            double intensity = strikeProgress < 0.15 ? 0.85 : (strikeProgress < 0.65 ? 1.0 : 0.45);
            int branchCount = strikeProgress < 0.65 ? 4 : 2;

            DrawJaggedBolt(p1, p2, intensity, branchCount);
            if (strikeProgress < 0.6)
            {
                DrawSecondaryArc(p1, p2, intensity * 0.75);
            }
            DrawAngularShockwave(waveCenter, shockwaveRadius, strikeProgress);
            DrawTrajectoryTrail(p1, p2, strikeProgress);
        }

        DrawFrame();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(frameInterval) };
        timer.Tick += (_, _) =>
        {
            elapsedMs += frameInterval;
            if (elapsedMs >= totalMs)
            {
                timer.Stop();
                Close();
                onCompleted?.Invoke();
                return;
            }
            DrawFrame();
        };
        timer.Start();
    }
    private void DrawJaggedBolt(Point start, Point end, double intensity, int branchCount)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 1) return;

        double nx = -dy / length;
        double ny = dx / length;
        int segments = Math.Clamp((int)(length / 45.0), 5, 14);

        var nodes = new List<Point>(segments + 1) { start };
        for (int i = 1; i < segments; i++)
        {
            double t = (double)i / segments;
            double jitter = (_rand.NextDouble() - 0.5) * 54.0;
            nodes.Add(new Point(start.X + (dx * t) + (nx * jitter), start.Y + (dy * t) + (ny * jitter)));
        }
        nodes.Add(end);

        // Отрисовка сегментов основного ствола с разной толщиной на разных участках
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            // Переменная толщина сегментов: от 4px до 11px
            double segmentFactor = Math.Sin((double)i / nodes.Count * Math.PI);
            double outerThickness = (4.0 + (segmentFactor * 6.5) + (_rand.NextDouble() * 3.0)) * intensity;

            var outerLine = new Line
            {
                X1 = nodes[i].X,
                Y1 = nodes[i].Y,
                X2 = nodes[i + 1].X,
                Y2 = nodes[i + 1].Y,
                Stroke = RedBrush,
                StrokeThickness = Math.Max(2.0, outerThickness),
                StrokeStartLineCap = PenLineCap.Flat,
                StrokeEndLineCap = PenLineCap.Flat
            };
            OverlayCanvas.Children.Add(outerLine);

            if (intensity > 0.5)
            {
                var coreLine = new Line
                {
                    X1 = nodes[i].X,
                    Y1 = nodes[i].Y,
                    X2 = nodes[i + 1].X,
                    Y2 = nodes[i + 1].Y,
                    Stroke = WhiteBrush,
                    StrokeThickness = Math.Max(1.0, outerThickness * 0.35),
                    StrokeStartLineCap = PenLineCap.Flat,
                    StrokeEndLineCap = PenLineCap.Flat
                };
                OverlayCanvas.Children.Add(coreLine);
            }
        }

        // Боковые разветвления и цифровые глитч-блоки
        DrawBranchesAndGlitches(nodes, branchCount, intensity);
    }
    private void DrawBranchesAndGlitches(List<Point> nodes, int branchCount, double intensity)
    {
        for (int b = 0; b < branchCount && nodes.Count > 3; b++)
        {
            int nodeIdx = _rand.Next(1, nodes.Count - 1);
            Point bStart = nodes[nodeIdx];
            double bAngle = (_rand.NextDouble() - 0.5) * Math.PI * 0.9;
            double bLen = 40.0 + (_rand.NextDouble() * 70.0);

            Point bMid = new(bStart.X + (Math.Cos(bAngle) * bLen * 0.5) + ((_rand.NextDouble() - 0.5) * 20),
                             bStart.Y + (Math.Sin(bAngle) * bLen * 0.5) + ((_rand.NextDouble() - 0.5) * 20));
            Point bEnd = new(bStart.X + (Math.Cos(bAngle) * bLen),
                             bStart.Y + (Math.Sin(bAngle) * bLen));

            var bPoly = new Polyline
            {
                Stroke = RedBrush,
                StrokeThickness = Math.Max(1.5, 3.5 * intensity),
                Points = new PointCollection { bStart, bMid, bEnd }
            };
            OverlayCanvas.Children.Add(bPoly);
        }

        // Цифровые кибер-глитчи вдоль траектории (прямоугольные блоки)
        if (intensity > 0.5)
        {
            int glitchCount = _rand.Next(2, 5);
            for (int g = 0; g < glitchCount; g++)
            {
                int idx = _rand.Next(0, nodes.Count);
                Point p = nodes[idx];

                var rect = new Rectangle
                {
                    Width = 10 + _rand.Next(16),
                    Height = 2 + _rand.Next(5),
                    Fill = _rand.Next(2) == 0 ? RedBrush : BlueBrush,
                    Opacity = 0.85
                };
                Canvas.SetLeft(rect, p.X + ((_rand.NextDouble() - 0.5) * 40));
                Canvas.SetTop(rect, p.Y + ((_rand.NextDouble() - 0.5) * 25));
                OverlayCanvas.Children.Add(rect);
            }
        }
    }

    private void DrawLockOnReticle(Point center, double baseRadius, double progress)
    {
        double size = baseRadius * (1.25 - (0.65 * progress));
        double bracket = Math.Max(12.0, size * 0.35);
        double opacity = 0.45 + (0.55 * progress);
        var brush = progress > 0.7 ? RedBrush : BlueBrush;

        // 4 угловых HUD-скобки
        int[] sx = [-1, 1, 1, -1];
        int[] sy = [-1, -1, 1, 1];
        for (int i = 0; i < 4; i++)
        {
            double cx = center.X + (sx[i] * size);
            double cy = center.Y + (sy[i] * size);
            var corner = new Polyline
            {
                Stroke = brush,
                StrokeThickness = 2.0,
                Opacity = opacity,
                Points = new PointCollection
                {
                    new(cx - (sx[i] * bracket), cy),
                    new(cx, cy),
                    new(cx, cy - (sy[i] * bracket))
                }
            };
            OverlayCanvas.Children.Add(corner);
        }

        // Центральное перекрестие
        double cross = 8.0 + (6.0 * (1.0 - progress));
        OverlayCanvas.Children.Add(new Line
        {
            X1 = center.X - cross,
            Y1 = center.Y,
            X2 = center.X + cross,
            Y2 = center.Y,
            Stroke = WhiteBrush,
            StrokeThickness = 1.5,
            Opacity = opacity
        });
        OverlayCanvas.Children.Add(new Line
        {
            X1 = center.X,
            Y1 = center.Y - cross,
            X2 = center.X,
            Y2 = center.Y + cross,
            Stroke = WhiteBrush,
            StrokeThickness = 1.5,
            Opacity = opacity
        });
    }

    private void DrawLeaderLine(Point start, Point end, double progress)
    {
        double curX = start.X + ((end.X - start.X) * progress);
        double curY = start.Y + ((end.Y - start.Y) * progress);
        OverlayCanvas.Children.Add(new Line
        {
            X1 = start.X,
            Y1 = start.Y,
            X2 = curX,
            Y2 = curY,
            Stroke = BlueBrush,
            StrokeThickness = 1.5,
            StrokeDashArray = LeaderDashArray,
            Opacity = 0.65
        });
    }

    private void DrawSecondaryArc(Point start, Point end, double intensity)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double len = Math.Sqrt((dx * dx) + (dy * dy));
        if (len < 1) return;

        double nx = -dy / len;
        double ny = dx / len;
        int segments = 6;
        var pts = new PointCollection { start };
        for (int i = 1; i < segments; i++)
        {
            double t = (double)i / segments;
            double offset = (_rand.NextDouble() - 0.5) * 90.0;
            pts.Add(new Point(start.X + (dx * t) + (nx * offset), start.Y + (dy * t) + (ny * offset)));
        }
        pts.Add(end);

        OverlayCanvas.Children.Add(new Polyline
        {
            Stroke = _rand.Next(3) == 0 ? GreenBrush : BlueBrush,
            StrokeThickness = Math.Max(1.5, 2.8 * intensity),
            Opacity = 0.85,
            Points = pts
        });
    }

    private void DrawAngularShockwave(Point center, double maxRadius, double progress)
    {
        if (progress > 0.85) return;
        double t = progress / 0.85;
        double r = 18.0 + (maxRadius * t);
        double chamfer = r * 0.42;
        double opacity = (1.0 - t) * 0.9;

        var oct = new Polygon
        {
            Stroke = t < 0.4 ? WhiteBrush : RedBrush,
            StrokeThickness = Math.Max(1.5, 4.0 * (1.0 - t)),
            Opacity = opacity,
            Points = new PointCollection
            {
                new(center.X - chamfer, center.Y - r),
                new(center.X + chamfer, center.Y - r),
                new(center.X + r, center.Y - chamfer),
                new(center.X + r, center.Y + chamfer),
                new(center.X + chamfer, center.Y + r),
                new(center.X - chamfer, center.Y + r),
                new(center.X - r, center.Y + chamfer),
                new(center.X - r, center.Y - chamfer)
            }
        };
        OverlayCanvas.Children.Add(oct);
    }

    private void DrawTrajectoryTrail(Point start, Point end, double progress)
    {
        double opacity = Math.Max(0.0, (1.0 - progress) * 0.7);
        if (opacity <= 0.05) return;

        for (int i = 0; i < 4; i++)
        {
            double t = 0.15 + (_rand.NextDouble() * 0.7);
            double px = start.X + ((end.X - start.X) * t) + ((_rand.NextDouble() - 0.5) * 36);
            double py = start.Y + ((end.Y - start.Y) * t) + ((_rand.NextDouble() - 0.5) * 36);

            var rect = new Rectangle
            {
                Width = 18 + _rand.Next(38),
                Height = 3 + _rand.Next(6),
                Fill = _rand.Next(2) == 0 ? RedBrush : BlueBrush,
                Opacity = opacity
            };
            Canvas.SetLeft(rect, px);
            Canvas.SetTop(rect, py);
            OverlayCanvas.Children.Add(rect);
        }
    }
}
