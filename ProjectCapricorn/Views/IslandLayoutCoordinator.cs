using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

/// <summary>
/// Раскладывает островки по независимым точкам крепления монитора и пересчитывает
/// позиции при показе, скрытии, развороте и смене точки крепления любого из них.
/// </summary>
internal sealed class IslandLayoutCoordinator
{
    private const double RightMarginDip = 16.0;
    private const double TopMarginDip = 16.0;
    private const double GapDip = 8.0;

    private readonly List<IIslandLayoutParticipant> _participants = [];
    private readonly Dictionary<string, IslandAnchor> _anchors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["music"] = IslandAnchor.TopRight,
        ["battery"] = IslandAnchor.TopRight,
        ["performance"] = IslandAnchor.TopRight
    };
    private bool _isArranging;

    public void Register(IIslandLayoutParticipant participant)
    {
        if (_participants.Any(p => p.LayoutKey == participant.LayoutKey)) return;
        _participants.Add(participant);
        participant.LayoutChanged += (_, _) => Arrange();
        Arrange();
    }

    /// <summary>Применяет точки крепления островков и пересчитывает раскладку.</summary>
    /// <param name="anchors">Точки крепления music / battery / performance.</param>
    public void SetAnchors(IslandAnchors anchors)
    {
        _anchors["music"] = anchors.Music;
        _anchors["battery"] = anchors.Battery;
        _anchors["performance"] = anchors.Performance;
        Arrange();
    }

    public void Arrange(string? monitorDeviceName = null)
    {
        if (_isArranging) return;
        _isArranging = true;
        try
        {
            if (monitorDeviceName is not null)
            {
                foreach (var participant in _participants)
                {
                    participant.MonitorDeviceName = monitorDeviceName;
                }
            }

            string? monitor = _participants.FirstOrDefault(p => p.IsIslandVisible)?.MonitorDeviceName;
            ScreenBounds work = ScreenBounds.FromWpfRect(DisplayMonitorHelper.ResolveMonitor(monitor).WorkAreaDip);
            var items = _participants
                .Select(p => new IslandLayoutItem(
                    p.LayoutKey,
                    p.IslandWidth,
                    p.IslandHeight,
                    p.IsIslandVisible,
                    _anchors.GetValueOrDefault(p.LayoutKey, IslandAnchor.TopRight)))
                .ToList();

            foreach (var placement in IslandLayoutCalculator.Arrange(items, work, RightMarginDip, TopMarginDip, GapDip))
            {
                IIslandLayoutParticipant target = _participants.First(p => p.LayoutKey == placement.Key);
                target.IslandLeft = placement.Left;
                target.IslandTop = placement.Top;
            }
        }
        finally
        {
            _isArranging = false;
        }
    }
}
