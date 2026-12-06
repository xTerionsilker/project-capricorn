using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Сервис режима «Фокус / Не беспокоить». Включает и выключает подавление напоминаний,
/// пранков, глитчей и островков, сохраняя флаг <see cref="AppSettings.FocusModeEnabled"/>.
/// </summary>
public sealed class FocusModeService : IFocusModeService
{
    private readonly ISettingsService _settingsService;
    private bool _isEnabled;

    /// <summary>Создаёт сервис, загружая начальное состояние из настроек.</summary>
    /// <param name="settingsService">Сервис хранения настроек.</param>
    public FocusModeService(ISettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _isEnabled = _settingsService.Load().FocusModeEnabled;
    }

    /// <inheritdoc />
    public bool IsEnabled => _isEnabled;

    /// <inheritdoc />
    public event Action<bool>? StateChanged;

    /// <inheritdoc />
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

    /// <inheritdoc />
    public bool Toggle() => SetEnabled(!_isEnabled);

    /// <inheritdoc />
    public void SyncFromSettings(bool enabled)
    {
        if (_isEnabled == enabled) return;
        _isEnabled = enabled;
        StateChanged?.Invoke(enabled);
    }
}
