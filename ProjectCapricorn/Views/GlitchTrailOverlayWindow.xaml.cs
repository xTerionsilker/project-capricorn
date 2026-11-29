using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class GlitchTrailOverlayWindow : Window
{
    private static readonly SolidColorBrush[] AccentBrushes =
    [
        CreateFrozenBrush(0xfe, 0x09, 0x2b), // Hazard Red
        CreateFrozenBrush(0x42, 0x80, 0xf1), // Electric Blue
        CreateFrozenBrush(0x0f, 0xff, 0x55), // Neon Green
        CreateFrozenBrush(0xf0, 0xf1, 0xf5)  // Ghost White
    ];

    private sealed class TrailItem
    {
        public required UIElement Element { get; init; }
        public double AgeSeconds { get; set; }
        public double LifetimeSeconds { get; init; }
        public double InitialOpacity { get; init; }
        public bool IsGlitchJitter { get; init; }
        public double BaseLeft { get; init; }
    }

    private readonly List<TrailItem> _items = new(64);
    private readonly DispatcherTimer _animTimer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private readonly Random _rand = new();
    private long _lastTick;
    private Point? _lastTrailCenter;

    public GlitchTrailOverlayWindow()
    {
        InitializeComponent();
        _animTimer.Tick += AnimTimer_Tick;
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.EnableClickThrough(this);
    }

    public void SyncBounds(Rect? targetBounds)
    {
        Rect bounds = targetBounds ?? new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        Left = bounds.Left;
        Top = bounds.Top;
        Width = Math.Max(1, bounds.Width);
        Height = Math.Max(1, bounds.Height);
    }

    public void ResetChain() => _lastTrailCenter = null;


    public void EmitTrail(
        Point charTopLeftScreen,
        double width,
        double height,
        ImageSource? spriteSource,
        bool isThrowGlide,
        double vx = 0,
        double vy = 0)
    {
        if (!IsVisible)
        {
            Show();
        }

        Point center = new(charTopLeftScreen.X + (width / 2.0), charTopLeftScreen.Y + (height / 2.0));
        if (_lastTrailCenter is Point prev)
        {
            double dist = (center - prev).Length;
            double minStep = isThrowGlide ? 14.0 : 20.0;
            if (dist < minStep) return;

            SpawnTracerLines(prev, center, width, height, isThrowGlide, vx, vy);
        }

        _lastTrailCenter = center;

        if (spriteSource != null)
        {
            SpawnGhost(charTopLeftScreen, width, height, spriteSource, isThrowGlide);
        }

        SpawnGlitchDebris(charTopLeftScreen, width, height, isThrowGlide);

        if (!_animTimer.IsEnabled)
        {
            _lastTick = Stopwatch.GetTimestamp();
            _animTimer.Start();
        }
    }

    private void SpawnGhost(Point charTopLeftScreen, double width, double height, ImageSource spriteSource, bool isThrowGlide)
    {
        var tint = AccentBrushes[_rand.Next(AccentBrushes.Length)];
        double offsetX = _rand.Next(-12, 13);
        double offsetY = _rand.Next(-6, 7);
        double left = (charTopLeftScreen.X - Left) + offsetX;
        double top = (charTopLeftScreen.Y - Top) + offsetY;
        double initialOpacity = isThrowGlide ? 0.42 : 0.28;

        var mask = new ImageBrush(spriteSource) { Stretch = Stretch.Uniform };
        mask.Freeze();

        var ghost = new Rectangle
        {
            Width = width,
            Height = height,
            Fill = tint,
            OpacityMask = mask,
            Opacity = initialOpacity,
            IsHitTestVisible = false
        };

        AddItem(ghost, left, top, isThrowGlide ? 0.28 : 0.22, initialOpacity, isGlitchJitter: true);
    }


    private void SpawnTracerLines(Point prev, Point current, double width, double height, bool isThrowGlide, double vx, double vy)
    {
        int count = isThrowGlide ? 3 : 2;
        double spread = Math.Min(width, height) * 0.34;
        double speed = Math.Sqrt((vx * vx) + (vy * vy));
        double speedBoost = isThrowGlide ? Math.Clamp(speed / 1800.0, 0.2, 1.4) : 0.35;

        for (int i = 0; i < count; i++)
        {
            double ox = (_rand.NextDouble() - 0.5) * spread * 2.0;
            double oy = (_rand.NextDouble() - 0.5) * spread * 2.0;
            double p1x = (prev.X - Left) + ox - (vx * 0.015 * speedBoost);
            double p1y = (prev.Y - Top) + oy - (vy * 0.015 * speedBoost);
            double p2x = (current.X - Left) + ox;
            double p2y = (current.Y - Top) + oy;

            double initialOpacity = isThrowGlide ? 0.78 : 0.52;
            var line = new Line
            {
                X1 = p1x,
                Y1 = p1y,
                X2 = p2x,
                Y2 = p2y,
                Stroke = AccentBrushes[_rand.Next(AccentBrushes.Length)],
                StrokeThickness = isThrowGlide ? _rand.Next(1, 3) : 1.2,
                Opacity = initialOpacity,
                IsHitTestVisible = false
            };

            AddItem(line, 0, 0, isThrowGlide ? 0.30 : 0.22, initialOpacity, isGlitchJitter: false, setCanvasPos: false);
        }
    }

    private void SpawnGlitchDebris(Point charTopLeftScreen, double width, double height, bool isThrowGlide)
    {
        int count = isThrowGlide ? _rand.Next(3, 6) : _rand.Next(1, 4);
        for (int i = 0; i < count; i++)
        {
            double barW = _rand.Next(18, Math.Max(24, (int)(width * 0.45)));
            double barH = _rand.Next(2, isThrowGlide ? 7 : 5);
            double left = (charTopLeftScreen.X - Left) + _rand.NextDouble() * Math.Max(1, width - barW);
            double top = (charTopLeftScreen.Y - Top) + _rand.NextDouble() * Math.Max(1, height - barH);
            double initialOpacity = isThrowGlide ? 0.65 : 0.45;

            var rect = new Rectangle
            {
                Width = barW,
                Height = barH,
                Fill = AccentBrushes[_rand.Next(AccentBrushes.Length)],
                Opacity = initialOpacity,
                IsHitTestVisible = false
            };

            AddItem(rect, left, top, isThrowGlide ? 0.26 : 0.19, initialOpacity, isGlitchJitter: true);
        }
    }


    private void AddItem(
        UIElement element,
        double left,
        double top,
        double lifetimeSeconds,
        double initialOpacity,
        bool isGlitchJitter,
        bool setCanvasPos = true)
    {
        while (_items.Count >= 90)
        {
            TrailCanvas.Children.Remove(_items[0].Element);
            _items.RemoveAt(0);
        }

        if (setCanvasPos)
        {
            Canvas.SetLeft(element, left);
            Canvas.SetTop(element, top);
        }

        TrailCanvas.Children.Add(element);
        _items.Add(new TrailItem
        {
            Element = element,
            LifetimeSeconds = lifetimeSeconds,
            InitialOpacity = initialOpacity,
            IsGlitchJitter = isGlitchJitter,
            BaseLeft = left
        });
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        long now = Stopwatch.GetTimestamp();
        double dt = Math.Min(0.05, Math.Max(0.0, (now - _lastTick) / (double)Stopwatch.Frequency));
        _lastTick = now;

        for (int i = _items.Count - 1; i >= 0; i--)
        {
            var item = _items[i];
            item.AgeSeconds += dt;
            double progress = item.AgeSeconds / item.LifetimeSeconds;
            if (progress >= 1.0)
            {
                TrailCanvas.Children.Remove(item.Element);
                _items.RemoveAt(i);
                continue;
            }

            item.Element.Opacity = item.InitialOpacity * (1.0 - progress);
            if (item.IsGlitchJitter)
            {
                Canvas.SetLeft(item.Element, item.BaseLeft + _rand.Next(-4, 5));
            }
        }

        if (_items.Count == 0)
        {
            _animTimer.Stop();
            _lastTrailCenter = null;
            if (IsVisible) Hide();
        }
    }
}