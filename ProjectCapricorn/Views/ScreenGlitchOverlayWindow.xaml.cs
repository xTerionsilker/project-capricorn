using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ProjectCapricorn.Constants;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

public partial class ScreenGlitchOverlayWindow : Window, IScreenGlitchOverlay
{
    private static SolidColorBrush[] GlitchBrushes => CapriPalette.GlitchColors;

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
        double left, top, width, height;
        if (targetMonitorBounds.HasValue)
        {
            var b = targetMonitorBounds.Value;
            left = b.Left;
            top = b.Top;
            width = b.Width;
            height = b.Height;
        }
        else
        {
            left = SystemParameters.VirtualScreenLeft;
            top = SystemParameters.VirtualScreenTop;
            width = SystemParameters.VirtualScreenWidth;
            height = SystemParameters.VirtualScreenHeight;
        }

        // Повторная синхронизация тех же границ не нужна: присваивание Left/Top/Width/Height
        // каждый раз инвалидирует layout полноэкранного окна.
        if (Math.Abs(Left - left) < 0.01 && Math.Abs(Top - top) < 0.01
            && Math.Abs(Width - width) < 0.01 && Math.Abs(Height - height) < 0.01)
        {
            return;
        }

        Left = left;
        Top = top;
        Width = width;
        Height = height;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowClickThroughHelper.MakeOverlayClickThrough(this);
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
        bool includeTearLines,
        Point? focusDip = null,
        double focusRadiusDip = 0)
    {
        ClearArtifacts();
        double w = Width > 0 ? Width : SystemParameters.PrimaryScreenWidth;
        double h = Height > 0 ? Height : SystemParameters.PrimaryScreenHeight;
        if (w <= 0 || h <= 0) return;

        Point? focus = null;
        double focusRadius = 260;
        if (focusDip.HasValue)
        {
            focus = new Point(focusDip.Value.X - Left, focusDip.Value.Y - Top);
            focusRadius = focusRadiusDip > 0 ? focusRadiusDip : 260;
        }

        int count = _rand.Next(minCount, maxCount + 1);
        for (int i = 0; i < count; i++)
        {
            double opacity = minOpacity + (_rand.NextDouble() * (maxOpacity - minOpacity));
            int roll = _rand.Next(100);

            if (focus.HasValue && includeTearLines && roll < 30)
            {
                AddScanlineTear(w, h, opacity, focus, focusRadius);
            }
            else if (focus.HasValue)
            {
                AddChromaticBlock(w, h, maxWidthRatio, maxHeightPx, opacity, focus, focusRadius);
            }
            else if (includeTearLines && roll < 28)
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

    private double FocusOffset(double radius) =>
        (((_rand.NextDouble() + _rand.NextDouble() + _rand.NextDouble()) / 3.0) - 0.5) * 2.0 * radius;

    private void AddScanlineTear(double w, double h, double opacity, Point? focus = null, double focusRadius = 260)
    {
        bool fullWidth = focus == null && _rand.Next(2) == 0;
        double tearWidth = focus == null
            ? (fullWidth ? w : w * (0.45 + (_rand.NextDouble() * 0.55)))
            : Math.Min(w, focusRadius * 2.0 * (0.55 + (_rand.NextDouble() * 0.45)));
        double tearHeight = _rand.Next(1, 4);
        double x = focus == null
            ? (fullWidth ? 0 : (_rand.Next(2) == 0 ? 0 : w - tearWidth))
            : Math.Clamp(focus.Value.X - (tearWidth / 2.0) + FocusOffset(focusRadius * 0.5), 0, Math.Max(0, w - tearWidth));
        double y = focus == null
            ? _rand.NextDouble() * Math.Max(1.0, h - tearHeight)
            : Math.Clamp(focus.Value.Y + FocusOffset(focusRadius * 0.65), 0, Math.Max(0, h - tearHeight));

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

    private void AddChromaticBlock(double w, double h, double maxWidthRatio, int maxHeightPx, double opacity, Point? focus = null, double focusRadius = 260)
    {
        double rectWidth = _rand.Next(18, Math.Max(28, (int)(w * maxWidthRatio)));
        if (focus.HasValue)
        {
            rectWidth = Math.Min(rectWidth, Math.Max(28, focusRadius * 0.9));
        }
        double rectHeight = _rand.Next(3, Math.Max(6, maxHeightPx));
        double x = focus.HasValue
            ? Math.Clamp(focus.Value.X + FocusOffset(focusRadius) - (rectWidth / 2.0), -rectWidth * 0.2, Math.Max(0, w - rectWidth * 0.8))
            : (_rand.NextDouble() * (w + rectWidth * 0.4)) - (rectWidth * 0.2);
        double y = focus.HasValue
            ? Math.Clamp(focus.Value.Y + FocusOffset(focusRadius * 0.7) - (rectHeight / 2.0), -rectHeight * 0.2, Math.Max(0, h - rectHeight * 0.8))
            : (_rand.NextDouble() * (h + rectHeight * 0.4)) - (rectHeight * 0.2);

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
}
