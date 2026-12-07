namespace ProjectCapricorn.Services;

public interface IFocusModeService
{
    bool IsEnabled { get; }

    event Action<bool>? StateChanged;

    bool SetEnabled(bool enabled);

    bool Toggle();

    void SyncFromSettings(bool enabled);
}
