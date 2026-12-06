namespace ProjectCapricorn.Services;

/// <summary>
/// Порт режима «Фокус / Не беспокоить»: единственный источник состояния подавления активности Капри.
/// </summary>
public interface IFocusModeService
{
    /// <summary>Активен ли режим фокуса.</summary>
    bool IsEnabled { get; }

    /// <summary>Возникает при каждом изменении состояния режима.</summary>
    event Action<bool>? StateChanged;

    /// <summary>Включает или выключает режим, сохраняя флаг в настройках.</summary>
    /// <param name="enabled">Требуемое состояние.</param>
    /// <returns>Фактическое состояние после изменения.</returns>
    bool SetEnabled(bool enabled);

    /// <summary>Переключает режим на противоположное состояние.</summary>
    /// <returns>Новое состояние.</returns>
    bool Toggle();

    /// <summary>Синхронизирует состояние после сброса настроек без повторной записи на диск.</summary>
    /// <param name="enabled">Состояние из загруженных настроек.</param>
    void SyncFromSettings(bool enabled);
}
