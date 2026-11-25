using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ProjectCapricorn.Views;

public partial class ScreenGlitchOverlayWindow : Window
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

    public ScreenGlitchOverlayWindow()
    {
        InitializeComponent();
        SyncBounds();
    }

    public void SyncBounds()
    {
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
        SetWindowLong(hwnd, GwlExStyle, exStyle | WsExTransparent | WsExToolWindow | WsExNoActivate);
    }

    public bool HasArtifacts => GlitchCanvas.Children.Count > 0;

    public void ClearArtifacts()
    {
        if (GlitchCanvas.Children.Count > 0)
        {
            GlitchCanvas.Children.Clear();
        }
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
            bool isWideBar = includeTearLines && _rand.Next(3) == 0;
            double rectWidth = isWideBar
                ? w * (0.25 + (_rand.NextDouble() * Math.Min(0.75, maxWidthRatio)))
                : _rand.Next(18, Math.Max(24, (int)(w * maxWidthRatio)));
            double rectHeight = isWideBar
                ? _rand.Next(2, Math.Max(4, maxHeightPx / 3))
                : _rand.Next(3, Math.Max(6, maxHeightPx));

            var rect = new Rectangle
            {
                Width = rectWidth,
                Height = rectHeight,
                Fill = GlitchBrushes[_rand.Next(GlitchBrushes.Length)],
                Opacity = minOpacity + (_rand.NextDouble() * (maxOpacity - minOpacity))
            };

            Canvas.SetLeft(rect, _rand.NextDouble() * Math.Max(1.0, w - rectWidth));
            Canvas.SetTop(rect, _rand.NextDouble() * Math.Max(1.0, h - rectHeight));
            GlitchCanvas.Children.Add(rect);
        }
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
