using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>
/// Порт сбора локальной телеметрии (CPU / GPU / RAM / диск / сеть / температура).
/// </summary>
public interface IPerformanceService
{
    /// <summary>Снимает текущий снимок нагрузки системы.</summary>
    /// <returns>Снимок показаний с меткой времени UTC.</returns>
    PerformanceSnapshot GetSnapshot();
}
