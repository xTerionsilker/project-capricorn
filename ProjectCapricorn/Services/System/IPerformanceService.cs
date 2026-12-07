using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

public interface IPerformanceService
{
    PerformanceSnapshot GetSnapshot();
}
