using System.Collections.Generic;
using System.Linq;

namespace ProjectCapricorn.Models;

/// <summary>Результат импорта или экспорта набора мод-паков.</summary>
public sealed record ModPackageResult(
    bool Success,
    IReadOnlyList<string> PackIds,
    IReadOnlyList<string> Errors)
{
    public static ModPackageResult Ok(IEnumerable<string> ids) => new(true, [.. ids], []);

    public static ModPackageResult Fail(string error) => new(false, [], [error]);

    public static ModPackageResult Fail(IEnumerable<string> errors) => new(false, [], [.. errors]);
}
