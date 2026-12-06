using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public sealed class FocusModeService : IFocusModeService
{
    private readonly ISettingsService _settingsService;
    private bool _isEnabled;

    public FocusModeService(ISettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _isEnabled = _settingsService.Load().FocusModeEnabled;
    }

    public bool IsEnabled => _isEnabled;

    public event Action<bool>? StateChanged;

    public bool SetEnabled(bool enabled)
    {
        if (_isEnabled == enabled) return _isEnabled;

        AppSettings settings = _settingsService.Load();
        settings.FocusModeEnabled = enabled;
        _settingsService.Save(settings);
        _isEnabled = enabled;
        StateChanged?.Invoke(enabled);
        return _isEnabled;
    }

    public bool Toggle() => SetEnabled(!_isEnabled);

    public void SyncFromSettings(bool enabled)
    {
        if (_isEnabled == enabled) return;
        _isEnabled = enabled;
        StateChanged?.Invoke(enabled);
    }
}
