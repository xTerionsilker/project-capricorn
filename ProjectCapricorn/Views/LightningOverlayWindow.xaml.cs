using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

/// <summary>
/// Характер удара молнии. Depart — Капри уходит сквозь шов на краю экрана,
/// Arrive — вскрывает шов и является в точке, Teleport — короткий переброс
/// (evade у края). Вид задаёт партитуру: направление веток, точку шва, длину «шрама».
/// </summary>
public enum LightningKind
{
    Depart,
    Arrive,
    Teleport
}

public partial class LightningOverlayWindow : Window
{
    private static SolidColorBrush RedBrush => CapriPalette.HazardRed;
    private static SolidColorBrush WhiteBrush => CapriPalette.GhostWhite;
    private static SolidColorBrush BlueBrush => CapriPalette.ElectricBlue;
    private static SolidColorBrush GreenBrush => CapriPalette.NeonGreen;
    private static SolidColorBrush VioletBrush => CapriPalette.Ultraviolet;
    private static readonly DoubleCollection LeaderDashArray = new([6, 4]);
    private readonly Random _rand = new();

    static LightningOverlayWindow() => LeaderDashArray.Freeze();

    private sealed class Branch
    {
        public required List<Point> Points { get; init; }
        public required double StartT { get; init; }
        public required bool Mint { get; init; }
    }

    private sealed class GlitchBlock
    {
        public required Point Pos { get; init; }
        public required double Width { get; init; }
        public required double Height { get; init; }
        public required int ColorIndex { get; init; }
    }

    private sealed class BoltGeometry
    {
        public required List<Point> Trunk { get; init; }
        public required List<double> SegmentFactors { get; init; }
        public required List<Branch> Branches { get; init; }
        public required List<Point> Secondary { get; init; }
        public required List<GlitchBlock> Blocks { get; init; }
        public required List<(double Width, double YOffset)> TearBars { get; init; }
        public required List<List<Point>> ScarFragments { get; init; }
    }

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
        WindowClickThroughHelper.HideFromTaskSwitcher(this);
        WindowClickThroughHelper.EnableClickThrough(this);
    }

    public static void Strike(Point from, Point to, int durationMs = 320, Action? onCompleted = null, Rect? targetBounds = null)
    {
        StrikeCinematic(LightningKind.Teleport, from, to, preStrikeMs: 0, strikeMs: durationMs, onCompleted: onCompleted, targetBounds: targetBounds);
    }

    public static void StrikeCinematic(
        LightningKind kind,
        Point from,
        Point to,
        int preStrikeMs = 0,
        int strikeMs = 340,
        double shockwaveRadius = 120,
        Point? shockwaveOrigin = null,
        Action? onStrikeStart = null,
        Action? onCompleted = null,
        Rect? targetBounds = null,
        int scarMs = -1)
    {
        var overlay = new LightningOverlayWindow(targetBounds);
        overlay.Show();
        overlay.RenderCinematicSequence(
            kind,
            from,
            to,
            preStrikeMs,
            strikeMs,
            shockwaveRadius,
            shockwaveOrigin ?? to,
            onStrikeStart,
            onCompleted,
            scarMs);
    }

    // Совместимая обёртка: старый флаг «прицел» больше не рисуется на цели,
    // он лишь выбирал вид Arrive с лидер-фазой от шва у края.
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
        StrikeCinematic(
            showLockOnReticle ? LightningKind.Arrive : LightningKind.Teleport,
            from,
            to,
            preStrikeMs,
            strikeMs,
            shockwaveRadius,
            shockwaveOrigin,
            onStrikeStart,
            onCompleted,
            targetBounds);
    }

    private void RenderCinematicSequence(
        LightningKind kind,
        Point from,
        Point to,
        int preStrikeMs,
        int strikeMs,
        double shockwaveRadius,
        Point shockwaveOrigin,
        Action? onStrikeStart,
        Action? onCompleted,
        int scarMs)
    {
        Point p1 = new(from.X - Left, from.Y - Top);
        Point p2 = new(to.X - Left, to.Y - Top);
        Point waveCenter = new(shockwaveOrigin.X - Left, shockwaveOrigin.Y - Top);
        Point seamPoint = kind == LightningKind.Depart ? p2 : p1;

        double dx = p2.X - p1.X;
        double dy = p2.Y - p1.Y;
        double length = Math.Sqrt((dx * dx) + (dy * dy));
        Point dir = length > 0 ? new Point(dx / length, dy / length) : new Point(1, 0);
        Point perp = new(-dir.Y, dir.X);

        // Геометрия строится один раз на удар: дальше кадры только раскрывают
        // и гасят готовый ствол, поэтому разряд распространяется, а не «кипит».
        BoltGeometry geo = GenerateBolt(p1, p2, kind, dir, perp);

        int scarDuration = scarMs >= 0 ? scarMs : kind switch
        {
            LightningKind.Depart => 320,
            LightningKind.Arrive => 200,
            _ => 160
        };

        int totalMs = preStrikeMs + strikeMs + scarDuration;
        int elapsedMs = 0;
        const int frameInterval = 16;
        bool strikeStarted = false;

        void DrawFrame()
        {
            OverlayCanvas.Children.Clear();

            if (elapsedMs < preStrikeMs)
            {
                double progress = preStrikeMs > 0 ? (double)elapsedMs / preStrikeMs : 1.0;
                DrawLeader(geo.Trunk, progress);
                DrawSeam(seamPoint, dir, perp, progress, alphaScale: 1.0);
                return;
            }

            int strikeElapsed = elapsedMs - preStrikeMs;

            if (strikeElapsed < strikeMs)
            {
                if (!strikeStarted)
                {
                    strikeStarted = true;
                    onStrikeStart?.Invoke();
                }

                double t = strikeMs > 0 ? Math.Clamp((double)strikeElapsed / strikeMs, 0.0, 1.0) : 1.0;

                double reveal = t < 0.25
                    ? 1.0 - Math.Pow(1.0 - (t / 0.25), 3.0)
                    : t < 0.65
                        ? 1.0
                        : 1.0 - (((t - 0.65) / 0.35) * 0.92);

                double intensity;
                if (t < 0.12)
                {
                    intensity = 0.55 + (0.6 * (t / 0.12));
                }
                else if (t < 0.65)
                {
                    intensity = 0.92 + (0.18 * Math.Sin(elapsedMs * 0.45)) + ((_rand.NextDouble() - 0.5) * 0.10);
                }
                else
                {
                    intensity = 1.0 - (((t - 0.65) / 0.35) * 0.55);
                }
                intensity = Math.Clamp(intensity, 0.15, 1.05);

                // Хроматическое расщепление самого ствола на пике.
                if (t is > 0.08 and < 0.5)
                {
                    double echoAlpha = 0.18 * (1.0 - ((t - 0.08) / 0.42));
                    DrawTrunk(geo, reveal, intensity, Offset(perp, 5), BlueBrush, thicknessScale: 0.7, alpha: echoAlpha);
                    DrawTrunk(geo, reveal, intensity, Offset(perp, -5), RedBrush, thicknessScale: 0.7, alpha: echoAlpha * 0.75);
                }

                DrawTrunk(geo, reveal, intensity);
                DrawBranches(geo, reveal, intensity, t);
                if (t < 0.6)
                {
                    DrawSecondary(geo.Secondary, intensity * (1.0 - (t / 0.6)) * 0.55, reveal);
                }
                DrawBlocks(geo, t);
                DrawShockwaves(waveCenter, shockwaveRadius, t);
                DrawTearFlare(waveCenter, t, geo);
                return;
            }

            if (!strikeStarted)
            {
                strikeStarted = true;
                onStrikeStart?.Invoke();
            }

            // Фаза «шрама»: ствола уже нет, у шва догорают трещины.
            double scarT = scarDuration > 0
                ? Math.Clamp((double)(strikeElapsed - strikeMs) / scarDuration, 0.0, 1.0)
                : 1.0;
            DrawScar(geo, scarT);
            DrawSeam(seamPoint, dir, perp, 1.0 - scarT, alphaScale: 1.0 - scarT);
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

    private static Point Offset(Point v, double scale) => new(v.X * scale, v.Y * scale);

    private static Point Add(Point a, Point b) => new(a.X + b.X, a.Y + b.Y);

    private static Point Rotate(Point v, double radians)
    {
        double cos = Math.Cos(radians);
        double sin = Math.Sin(radians);
        return new Point((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos));
    }

    private BoltGeometry GenerateBolt(Point start, Point end, LightningKind kind, Point dir, Point perp)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double length = Math.Sqrt((dx * dx) + (dy * dy));
        int segments = Math.Clamp((int)(length / 45.0), 5, 14);

        var trunk = new List<Point>(segments + 1) { start };
        for (int i = 1; i < segments; i++)
        {
            double t = (double)i / segments;
            double taper = 0.25 + (0.75 * Math.Sin(Math.PI * t));
            double jitter = (_rand.NextDouble() - 0.5) * 54.0 * taper;
            trunk.Add(new Point(
                start.X + (dx * t) + (perp.X * jitter),
                start.Y + (dy * t) + (perp.Y * jitter)));
        }
        trunk.Add(end);

        var segmentFactors = new List<double>(segments);
        for (int i = 0; i < segments; i++)
        {
            segmentFactors.Add(_rand.NextDouble() * 3.0);
        }

        // Ветки: уход — «метлой» назад, приход — вперёд по ходу, телепорт — в стороны.
        var branches = new List<Branch>();
        for (int b = 0; b < 4 && trunk.Count > 3; b++)
        {
            int nodeIdx = _rand.Next(1, trunk.Count - 1);
            Point bStart = trunk[nodeIdx];
            double side = _rand.Next(2) == 0 ? -1.0 : 1.0;
            double angleDeg = kind switch
            {
                LightningKind.Depart => 115.0 + (_rand.NextDouble() * 40.0),
                LightningKind.Arrive => 25.0 + (_rand.NextDouble() * 40.0),
                _ => 65.0 + (_rand.NextDouble() * 45.0)
            };
            Point branchDir = Rotate(dir, side * angleDeg * (Math.PI / 180.0));
            double branchLen = 40.0 + (_rand.NextDouble() * 70.0);

            Point mid = Add(
                Add(bStart, Offset(branchDir, branchLen * 0.5)),
                Offset(perp, (_rand.NextDouble() - 0.5) * 20.0));
            Point branchEnd = Add(
                Add(bStart, Offset(branchDir, branchLen)),
                Offset(perp, (_rand.NextDouble() - 0.5) * 16.0));

            branches.Add(new Branch
            {
                Points = [bStart, mid, branchEnd],
                StartT = (double)nodeIdx / segments,
                Mint = _rand.Next(3) == 0
            });
        }

        var secondary = new List<Point>(8) { start };
        const int secondarySegments = 6;
        for (int i = 1; i < secondarySegments; i++)
        {
            double t = (double)i / secondarySegments;
            double offsetAmount = (_rand.NextDouble() - 0.5) * 36.0;
            secondary.Add(new Point(
                start.X + (dx * t) + (perp.X * offsetAmount),
                start.Y + (dy * t) + (perp.Y * offsetAmount)));
        }
        secondary.Add(end);

        var blocks = new List<GlitchBlock>();
        for (int g = 0; g < 4; g++)
        {
            Point node = trunk[_rand.Next(trunk.Count)];
            blocks.Add(new GlitchBlock
            {
                Pos = new Point(
                    node.X + ((_rand.NextDouble() - 0.5) * 44),
                    node.Y + ((_rand.NextDouble() - 0.5) * 28)),
                Width = 10 + _rand.Next(16),
                Height = 2 + _rand.Next(5),
                ColorIndex = _rand.Next(3)
            });
        }

        var tearBars = new List<(double, double)>
        {
            (70 + _rand.Next(70), -7),
            (100 + _rand.Next(90), 0),
            (60 + _rand.Next(70), 7)
        };

        // «Шрам»: короткие трещины от шва вглубь экрана.
        Point seam = kind == LightningKind.Depart ? end : start;
        Point inward = kind == LightningKind.Arrive
            ? dir
            : new Point(-dir.X, -dir.Y);
        var scarFragments = new List<List<Point>>();
        for (int s = 0; s < 3; s++)
        {
            double fragLen = 18.0 + (_rand.NextDouble() * 38.0);
            Point p0 = Add(seam, Offset(perp, (_rand.NextDouble() - 0.5) * 16.0));
            Point p1 = Add(Add(p0, Offset(inward, fragLen * 0.5)), Offset(perp, (_rand.NextDouble() - 0.5) * 10.0));
            Point p2 = Add(Add(p0, Offset(inward, fragLen)), Offset(perp, (_rand.NextDouble() - 0.5) * 14.0));
            scarFragments.Add([p0, p1, p2]);
        }

        return new BoltGeometry
        {
            Trunk = trunk,
            SegmentFactors = segmentFactors,
            Branches = branches,
            Secondary = secondary,
            Blocks = blocks,
            TearBars = tearBars,
            ScarFragments = scarFragments
        };
    }

    private void DrawTrunk(
        BoltGeometry geo,
        double revealEnd,
        double intensity,
        Point? offset = null,
        SolidColorBrush? outerBrushOverride = null,
        double thicknessScale = 1.0,
        double alpha = 1.0)
    {
        var trunk = geo.Trunk;
        int segmentCount = trunk.Count - 1;
        Point off = offset ?? new Point(0, 0);

        for (int i = 0; i < segmentCount; i++)
        {
            double segStartT = (double)i / segmentCount;
            if (segStartT >= revealEnd)
            {
                break;
            }

            double segEndT = (double)(i + 1) / segmentCount;
            Point a = Add(trunk[i], off);
            Point b = Add(trunk[i + 1], off);
            if (segEndT > revealEnd)
            {
                double frac = (revealEnd - segStartT) / (segEndT - segStartT);
                b = new Point(a.X + ((b.X - a.X) * frac), a.Y + ((b.Y - a.Y) * frac));
            }

            double midT = ((double)i + 0.5) / segmentCount;
            double segmentFactor = Math.Sin(midT * Math.PI);
            double extra = i < geo.SegmentFactors.Count ? geo.SegmentFactors[i] : 0.0;
            double thickness = (4.0 + (segmentFactor * 6.5) + extra) * intensity * thicknessScale;

            OverlayCanvas.Children.Add(new Line
            {
                X1 = a.X,
                Y1 = a.Y,
                X2 = b.X,
                Y2 = b.Y,
                Stroke = outerBrushOverride ?? VioletBrush,
                StrokeThickness = Math.Max(1.2, thickness),
                StrokeStartLineCap = PenLineCap.Flat,
                StrokeEndLineCap = PenLineCap.Flat,
                Opacity = alpha
            });

            if (outerBrushOverride == null && intensity > 0.5)
            {
                OverlayCanvas.Children.Add(new Line
                {
                    X1 = a.X,
                    Y1 = a.Y,
                    X2 = b.X,
                    Y2 = b.Y,
                    Stroke = WhiteBrush,
                    StrokeThickness = Math.Max(1.0, thickness * 0.35),
                    StrokeStartLineCap = PenLineCap.Flat,
                    StrokeEndLineCap = PenLineCap.Flat,
                    Opacity = alpha
                });
            }
        }
    }

    private void DrawBranches(BoltGeometry geo, double revealEnd, double intensity, double t)
    {
        double fade = t < 0.5 ? 1.0 : 1.0 - (((t - 0.5) / 0.5) * 0.7);
        foreach (var branch in geo.Branches)
        {
            if (branch.StartT > revealEnd)
            {
                continue;
            }

            OverlayCanvas.Children.Add(new Polyline
            {
                Stroke = branch.Mint ? GreenBrush : VioletBrush,
                StrokeThickness = Math.Max(1.2, 3.0 * intensity),
                Opacity = Math.Clamp(fade * intensity, 0.0, 1.0),
                Points = new PointCollection(branch.Points)
            });
        }
    }

    private void DrawSecondary(List<Point> points, double intensity, double revealEnd)
    {
        OverlayCanvas.Children.Add(new Polyline
        {
            Stroke = GreenBrush,
            StrokeThickness = Math.Max(1.0, 1.8 * intensity),
            Opacity = Math.Clamp(intensity * 0.85, 0.0, 1.0),
            Points = new PointCollection(PartialPoints(points, revealEnd))
        });
    }

    private static List<Point> PartialPoints(List<Point> points, double fraction)
    {
        var result = new List<Point> { points[0] };
        int segmentCount = points.Count - 1;
        for (int i = 0; i < segmentCount; i++)
        {
            double segStartT = (double)i / segmentCount;
            double segEndT = (double)(i + 1) / segmentCount;
            if (fraction <= segStartT)
            {
                break;
            }

            if (fraction >= segEndT)
            {
                result.Add(points[i + 1]);
            }
            else
            {
                double frac = (fraction - segStartT) / (segEndT - segStartT);
                Point a = points[i];
                Point b = points[i + 1];
                result.Add(new Point(a.X + ((b.X - a.X) * frac), a.Y + ((b.Y - a.Y) * frac)));
                break;
            }
        }

        return result;
    }

    private void DrawBlocks(BoltGeometry geo, double t)
    {
        if (t >= 0.55)
        {
            return;
        }

        double alpha = 0.85 * (1.0 - (t / 0.55));
        foreach (var block in geo.Blocks)
        {
            var rect = new Rectangle
            {
                Width = block.Width,
                Height = block.Height,
                Fill = block.ColorIndex switch
                {
                    0 => VioletBrush,
                    1 => BlueBrush,
                    _ => RedBrush
                },
                Opacity = alpha
            };
            Canvas.SetLeft(rect, block.Pos.X);
            Canvas.SetTop(rect, block.Pos.Y);
            OverlayCanvas.Children.Add(rect);
        }
    }

    private void DrawLeader(List<Point> trunk, double progress)
    {
        OverlayCanvas.Children.Add(new Polyline
        {
            Stroke = VioletBrush,
            StrokeThickness = 2.0,
            StrokeDashArray = LeaderDashArray,
            Opacity = 0.8,
            Points = new PointCollection(PartialPoints(trunk, progress))
        });
    }

    private void DrawSeam(Point center, Point dir, Point perp, double progress, double alphaScale)
    {
        double halfLength = (7.0 + (19.0 * progress));
        double opacity = (0.45 + (0.5 * progress)) * alphaScale;
        foreach (double along in new[] { -7.0, 0.0, 7.0 })
        {
            Point c = Add(center, Offset(dir, along));
            OverlayCanvas.Children.Add(new Line
            {
                X1 = c.X - (perp.X * halfLength),
                Y1 = c.Y - (perp.Y * halfLength),
                X2 = c.X + (perp.X * halfLength),
                Y2 = c.Y + (perp.Y * halfLength),
                Stroke = VioletBrush,
                StrokeThickness = along == 0 ? 3.0 : 1.5,
                Opacity = opacity
            });
        }
    }

    private void DrawShockwaves(Point center, double maxRadius, double t)
    {
        DrawShockwaveRing(center, maxRadius, t, start: 0.0, duration: 0.45, radiusScale: 1.0, brush: VioletBrush, maxThickness: 3.5, maxOpacity: 0.55);
        DrawShockwaveRing(center, maxRadius, t, start: 0.18, duration: 0.42, radiusScale: 0.72, brush: RedBrush, maxThickness: 2.5, maxOpacity: 0.4);
    }

    private void DrawShockwaveRing(Point center, double maxRadius, double t, double start, double duration, double radiusScale, SolidColorBrush brush, double maxThickness, double maxOpacity)
    {
        double lt = (t - start) / duration;
        if (lt is < 0.0 or > 1.0)
        {
            return;
        }

        double eased = 1.0 - (Math.Pow(1.0 - lt, 3.0));
        double r = 14.0 + (maxRadius * radiusScale * eased);
        double chamfer = r * 0.42;

        OverlayCanvas.Children.Add(new Polygon
        {
            Stroke = brush,
            StrokeThickness = Math.Max(1.2, maxThickness * (1.0 - lt)),
            Opacity = maxOpacity * (1.0 - lt),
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
        });
    }

    private void DrawTearFlare(Point center, double t, BoltGeometry geo)
    {
        if (t >= 0.4)
        {
            return;
        }

        double fade = 1.0 - (t / 0.4);
        for (int i = 0; i < geo.TearBars.Count; i++)
        {
            var (width, yOffset) = geo.TearBars[i];
            double barWidth = width * (1.0 - (t * 0.5));
            var rect = new Rectangle
            {
                Width = barWidth,
                Height = 2.5,
                Fill = i == 1 ? RedBrush : VioletBrush,
                Opacity = 0.8 * fade
            };
            Canvas.SetLeft(rect, center.X - (barWidth / 2.0) + ((i - 1) * 10.0));
            Canvas.SetTop(rect, center.Y + yOffset);
            OverlayCanvas.Children.Add(rect);
        }
    }

    private void DrawScar(BoltGeometry geo, double scarT)
    {
        double alpha = (1.0 - scarT) * 0.9;
        for (int i = 0; i < geo.ScarFragments.Count; i++)
        {
            OverlayCanvas.Children.Add(new Polyline
            {
                Stroke = i == 2 ? GreenBrush : VioletBrush,
                StrokeThickness = (2.2 * (1.0 - (scarT * 0.5))) + 0.8,
                Opacity = alpha,
                Points = new PointCollection(geo.ScarFragments[i])
            });
        }
    }
}
