using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class ScreenGlitchOverlayWindow : Window, IScreenGlitchOverlay
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private static readonly SolidColorBrush[] GlitchBrushes =
    [
        CreateFrozenBrush(0xfe, 0x09, 0x2b), // Hazard Red
        CreateFrozenBrush(0x42, 0x80, 0xf1), // Electric Blue
        CreateFrozenBrush(0x0f, 0xff, 0x55), // Neon Green
        CreateFrozenBrush(0xf0, 0xf1, 0xf5), // Ghost White
        CreateFrozenBrush(0x04, 0x00, 0x14)  // Deep Void
    ];

    private readonly Random _rand = new();
    private readonly List<Rectangle> _rectPool = [];
    private int _activeRectCount;

    public ScreenGlitchOverlayWindow()
    {
        InitializeComponent();
        SyncBounds();
    }

    public void SyncBounds(ScreenBounds? targetMonitorBounds = null) =>
        SyncBounds(targetMonitorBounds?.ToWpfRect());

    public void SyncBounds(Rect? targetMonitorBounds)
    {
        if (targetMonitorBounds.HasValue)
        {
            var b = targetMonitorBounds.Value;
            Left = b.Left;
            Top = b.Top;
            Width = b.Width;
            Height = b.Height;
            return;
        }

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLong(hwnd, GwlExStyle);
        _ = SetWindowLong(hwnd, GwlExStyle, exStyle | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    public void ClearArtifacts()
    {
        for (int i = 0; i < _activeRectCount; i++)
        {
            _rectPool[i].Visibility = Visibility.Collapsed;
        }
        _activeRectCount = 0;
    }

    public void RenderArtifacts(
        int minCount,
        int maxCount,
        double maxWidthRatio,
        int maxHeightPx,
        double minOpacity,
        double maxOpacity,
        bool includeTearLines)
    {
        ClearArtifacts();
        double w = Width > 0 ? Width : SystemParameters.PrimaryScreenWidth;
        double h = Height > 0 ? Height : SystemParameters.PrimaryScreenHeight;
        if (w <= 0 || h <= 0) return;

        int count = _rand.Next(minCount, maxCount + 1);
        for (int i = 0; i < count; i++)
        {
            double opacity = minOpacity + (_rand.NextDouble() * (maxOpacity - minOpacity));
            int roll = _rand.Next(100);

            if (includeTearLines && roll < 28)
            {
                AddScanlineTear(w, h, opacity);
            }
            else if (roll < 62)
            {
                AddEdgeArtifact(w, h, maxWidthRatio, maxHeightPx, opacity);
            }
            else
            {
                AddChromaticBlock(w, h, maxWidthRatio, maxHeightPx, opacity);
            }
        }
    }

    private void AddScanlineTear(double w, double h, double opacity)
    {
        bool fullWidth = _rand.Next(2) == 0;
        double tearWidth = fullWidth ? w : w * (0.45 + (_rand.NextDouble() * 0.55));
        double tearHeight = _rand.Next(1, 4);
        double x = fullWidth ? 0 : (_rand.Next(2) == 0 ? 0 : w - tearWidth);
        double y = _rand.NextDouble() * Math.Max(1.0, h - tearHeight);

        var primaryBrush = GlitchBrushes[_rand.Next(GlitchBrushes.Length)];
        AddRect(x, y, tearWidth, tearHeight, primaryBrush, opacity);

        var splitBrush = PickContrastingBrush(primaryBrush);
        double shiftY = _rand.Next(2) == 0 ? -1.5 : 1.5;
        double shiftX = (_rand.Next(2) == 0 ? -1 : 1) * _rand.Next(6, 22);
        AddRect(x + shiftX, y + shiftY, tearWidth, Math.Max(1, tearHeight - 1), splitBrush, opacity * 0.7);
    }

    private void AddEdgeArtifact(double w, double h, double maxWidthRatio, int maxHeightPx, double opacity)
    {
        int edge = _rand.Next(4); // 0=left, 1=right, 2=top, 3=bottom
        double rectWidth = edge >= 2
            ? _rand.Next(40, Math.Max(60, (int)(w * Math.Min(0.7, maxWidthRatio * 1.4))))
            : _rand.Next(18, Math.Max(28, (int)(w * maxWidthRatio)));
        double rectHeight = edge < 2
            ? _rand.Next(3, Math.Max(8, maxHeightPx))
            : _rand.Next(2, Math.Max(5, maxHeightPx / 2));

        double bleed = _rand.NextDouble() * 0.35;
        double x = edge switch
        {
            0 => -rectWidth * bleed,
            1 => w - rectWidth * (1.0 - bleed),
            _ => _rand.NextDouble() * Math.Max(1.0, w - rectWidth)
        };
        double y = edge switch
        {
            2 => -rectHeight * bleed,
            3 => h - rectHeight * (1.0 - bleed),
            _ => _rand.NextDouble() * Math.Max(1.0, h - rectHeight)
        };

        var primaryBrush = GlitchBrushes[_rand.Next(GlitchBrushes.Length)];
        AddRect(x, y, rectWidth, rectHeight, primaryBrush, opacity);

        if (_rand.Next(2) == 0)
        {
            var splitBrush = PickContrastingBrush(primaryBrush);
            double shiftX = edge == 0 ? _rand.Next(4, 14) : (edge == 1 ? -_rand.Next(4, 14) : (_rand.Next(2) == 0 ? -6 : 6));
            AddRect(x + shiftX, y + (_rand.Next(3) - 1), rectWidth * 0.85, Math.Max(2, rectHeight * 0.7), splitBrush, opacity * 0.65);
        }
    }

    private void AddChromaticBlock(double w, double h, double maxWidthRatio, int maxHeightPx, double opacity)
    {
        double rectWidth = _rand.Next(18, Math.Max(28, (int)(w * maxWidthRatio)));
        double rectHeight = _rand.Next(3, Math.Max(6, maxHeightPx));
        double x = (_rand.NextDouble() * (w + rectWidth * 0.4)) - (rectWidth * 0.2);
        double y = (_rand.NextDouble() * (h + rectHeight * 0.4)) - (rectHeight * 0.2);

        var primaryBrush = GlitchBrushes[_rand.Next(GlitchBrushes.Length)];
        AddRect(x, y, rectWidth, rectHeight, primaryBrush, opacity);

        var splitBrush = PickContrastingBrush(primaryBrush);
        double shiftX = (_rand.Next(2) == 0 ? -1 : 1) * _rand.Next(4, 16);
        double shiftY = _rand.Next(3) - 1;
        AddRect(x + shiftX, y + shiftY, rectWidth, rectHeight, splitBrush, opacity * 0.65);
    }

    private SolidColorBrush PickContrastingBrush(SolidColorBrush primary)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var candidate = GlitchBrushes[_rand.Next(GlitchBrushes.Length)];
            if (!ReferenceEquals(candidate, primary)) return candidate;
        }
        return ReferenceEquals(primary, GlitchBrushes[0]) ? GlitchBrushes[1] : GlitchBrushes[0];
    }

    private void AddRect(double x, double y, double width, double height, SolidColorBrush brush, double opacity)
    {
        Rectangle rect;
        if (_activeRectCount < _rectPool.Count)
        {
            rect = _rectPool[_activeRectCount];
        }
        else
        {
            rect = new Rectangle();
            _rectPool.Add(rect);
            GlitchCanvas.Children.Add(rect);
        }

        _activeRectCount++;
        rect.Width = Math.Max(1, width);
        rect.Height = Math.Max(1, height);
        rect.Fill = brush;
        rect.Opacity = Math.Clamp(opacity, 0.05, 1.0);
        rect.Visibility = Visibility.Visible;
        Canvas.SetLeft(rect, x);
        Canvas.SetTop(rect, y);
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
