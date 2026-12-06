namespace ProjectCapricorn.Views;

/// <summary>Островок, участвующий в общей раскладке правой HUD-рейки.</summary>
internal interface IIslandLayoutParticipant
{
    string LayoutKey { get; }
    string? MonitorDeviceName { get; set; }
    bool IsIslandVisible { get; }
    double IslandWidth { get; }
    double IslandHeight { get; }
    double IslandLeft { set; }
    double IslandTop { set; }
    event EventHandler? LayoutChanged;
}
