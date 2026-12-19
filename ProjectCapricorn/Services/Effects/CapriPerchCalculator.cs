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
    double BoundsRightFraction);

public static class CapriPerchCalculator
{
    // Сидят: спрайты 1 и 4 (таз/бёдра на гребне, ноги/рука свисают с фронта ниже линии контакта);
    // лежат: спрайты 2 и 5 (горизонтальное тело на линии контакта).
    // Контакт — не самая нижняя точка силуэта, а опорная линия тела (проверено композитами спрайт+гребень).
    public static readonly CapriPerchPose SitSprite1 = new(0, 0.60, 0.11, 0.90);
    public static readonly CapriPerchPose LieSprite2 = new(1, 0.76, 0.00, 0.95);
    public static readonly CapriPerchPose SitSprite4 = new(3, 0.69, 0.02, 0.95);
    public static readonly CapriPerchPose LieSprite5 = new(4, 0.74, 0.02, 0.94);

    // Погружение опорной линии под гребень: силуэт гарантированно перекрывает край окна без щели.
    public const double SinkFraction = 0.035;

    public static readonly IReadOnlyList<CapriPerchPose> Poses = [SitSprite1, LieSprite2, SitSprite4, LieSprite5];

    // Раскладка спрайта поверх верхнего края окна: силуэт целиком над гребнем
    // (свисающие части — ниже линии контакта), гребень не ближе к верху рабочей
    // области, чем нужно спрайту с паддинг-рамкой окна Капри. placementFraction
    // (0..1) — точка на гребне: 0 — у левого края, 1 — у правого.
    public static bool TryCalculate(
        Rect windowDip,
        Rect workDip,
        double spriteSizeDip,
        double paddingDip,
        CapriPerchPose pose,
        double placementFraction,
        out Rect spriteRectDip)
    {
        spriteRectDip = default;
        ArgumentNullException.ThrowIfNull(pose);
        if (spriteSizeDip <= 0 || windowDip.Width <= 0 || windowDip.Height <= 0
            || workDip.Width <= 0 || workDip.Height <= 0)
        {
            return false;
        }

        double margin = Math.Max(8.0, spriteSizeDip * 0.04);
        double boundsWidth = (pose.BoundsRightFraction - pose.BoundsLeftFraction) * spriteSizeDip;
        if (windowDip.Width < boundsWidth + (margin * 2.0)) return false;

        // Линия контакта — на гребне окна с погружением (SinkFraction), чтобы не было щели.
        double top = windowDip.Top - (pose.ContactBottomFraction * spriteSizeDip) + (spriteSizeDip * SinkFraction);
        if (top < workDip.Top + paddingDip) return false;
        if (top + spriteSizeDip > workDip.Bottom - paddingDip) return false;

        double low = windowDip.Left + margin - (pose.BoundsLeftFraction * spriteSizeDip);
        double high = windowDip.Right - margin - (pose.BoundsRightFraction * spriteSizeDip);
        low = Math.Max(low, workDip.Left + paddingDip);
        high = Math.Min(high, workDip.Right - paddingDip - spriteSizeDip);
        if (high < low) return false;

        double fraction = Math.Clamp(placementFraction, 0.0, 1.0);
        double left = low + ((high - low) * fraction);
        spriteRectDip = new Rect(left, top, spriteSizeDip, spriteSizeDip);
        return true;
    }
}
