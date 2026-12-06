using ProjectCapricorn.Models;
using ProjectCapricorn.Services;

namespace ProjectCapricorn.Views;

/// <summary>
/// Держит все островки в одной колонке у правого края монитора и пересчитывает
/// позиции при показе, скрытии и развороте любого из них.
/// </summary>
internal sealed class IslandLayoutCoordinator
{
    private const double RightMarginDip = 16.0;
    private const double TopMarginDip = 16.0;
    private const double GapDip = 8.0;

    private readonly List<IIslandLayoutParticipant> _participants = [];
    private bool _isArranging;

    public void Register(IIslandLayoutParticipant participant)
    {
        if (_participants.Any(p => p.LayoutKey == participant.LayoutKey)) return;
        _participants.Add(participant);
        participant.LayoutChanged += (_, _) => Arrange();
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
                .Select(p => new IslandLayoutItem(p.LayoutKey, p.IslandWidth, p.IslandHeight, p.IsIslandVisible))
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
