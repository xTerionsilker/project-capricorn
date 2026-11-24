using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ProjectCapricorn.Views;

public partial class LightningOverlayWindow : Window
{
    private static readonly Brush RedBrush = new SolidColorBrush(Color.FromRgb(0xfe, 0x09, 0x2b));
    private static readonly Brush WhiteBrush = new SolidColorBrush(Color.FromRgb(0xf0, 0xf1, 0xf5));
    private static readonly Brush BlueBrush = new SolidColorBrush(Color.FromRgb(0x42, 0x80, 0xf1));
    private readonly Random _rand = new();

    public LightningOverlayWindow()
    {
        InitializeComponent();
        var work = SystemParameters.WorkArea;
        Left = work.Left;
        Top = work.Top;
        Width = work.Width;
        Height = work.Height;
    }

    public static void Strike(Point from, Point to, int durationMs = 320, Action? onCompleted = null)
    {
        var overlay = new LightningOverlayWindow();
        overlay.Show();
        overlay.RenderCinematicLightning(from, to, durationMs, onCompleted);
    }

    private void RenderCinematicLightning(Point from, Point to, int durationMs, Action? onCompleted)
    {
        Point p1 = new(from.X - Left, from.Y - Top);
        Point p2 = new(to.X - Left, to.Y - Top);

        int elapsedMs = 0;
        const int frameInterval = 40;

        void DrawFrame()
        {
            OverlayCanvas.Children.Clear();

            // Фаза 1: Лидер (0-50мс), Фаза 2: Главный удар (50-220мс), Фаза 3: Остаточный глитч (220-320мс)
            double intensity = elapsedMs < 50 ? 0.6 : (elapsedMs < 220 ? 1.0 : 0.4);
            int branchCount = elapsedMs < 50 ? 1 : (elapsedMs < 220 ? 3 : 1);

            DrawJaggedBolt(p1, p2, intensity, branchCount);
        }

        DrawFrame();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(frameInterval) };
        timer.Tick += (_, _) =>
        {
            elapsedMs += frameInterval;
            if (elapsedMs >= durationMs)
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
                X1 = nodes[i].X, Y1 = nodes[i].Y,
                X2 = nodes[i + 1].X, Y2 = nodes[i + 1].Y,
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
                    X1 = nodes[i].X, Y1 = nodes[i].Y,
                    X2 = nodes[i + 1].X, Y2 = nodes[i + 1].Y,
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
}
