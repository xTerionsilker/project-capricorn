namespace ProjectCapricorn.Models;

/// <summary>
/// Прямоугольная область экрана в аппаратно-независимых единицах (без привязки к WPF).
/// </summary>
public readonly record struct ScreenBounds(double Left, double Top, double Width, double Height)
{
    public System.Windows.Rect ToWpfRect() => new(Left, Top, Width, Height);

    public static ScreenBounds FromWpfRect(System.Windows.Rect rect) =>
        new(rect.Left, rect.Top, rect.Width, rect.Height);
}
