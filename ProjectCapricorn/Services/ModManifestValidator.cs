using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using ProjectCapricorn.Models;

namespace ProjectCapricorn.Services;

/// <summary>Проверяет структуру manifest.json и совместимость пака с версией приложения.</summary>
public static class ModManifestValidator
{
    private static readonly Regex IdPattern = new(
        "^[a-z0-9][a-z0-9_.-]{0,62}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Возвращает список ошибок манифеста (пустой список — манифест корректен).</summary>
    public static IReadOnlyList<string> Validate(ModManifest? manifest)
    {
        var errors = new List<string>();
        if (manifest is null)
        {
            errors.Add("Манифест отсутствует или повреждён.");
            return errors;
        }

        if (manifest.Schema != ModManifest.CurrentSchema)
            errors.Add($"Неподдерживаемая версия формата манифеста: {manifest.Schema}.");

        ValidateId(manifest.Id, "идентификатор", errors);
        if (string.IsNullOrWhiteSpace(manifest.Name)) errors.Add("Не указано имя пака.");
        if (string.IsNullOrWhiteSpace(manifest.Author)) errors.Add("Не указан автор пака.");
        ValidateVersion(manifest.Version, "версия пака", errors, required: true);
        ValidateVersion(manifest.AppMin, "минимальная версия приложения", errors, required: false);
        ValidateVersion(manifest.AppMax, "максимальная версия приложения", errors, required: false);

        if (ModVersion.TryParse(manifest.AppMin, out var min)
            && ModVersion.TryParse(manifest.AppMax, out var max)
            && min.CompareTo(max) > 0)
        {
            errors.Add("Минимальная версия приложения больше максимальной.");
        }

        ValidateDependencies(manifest, errors);
        ValidatePreview(manifest.Preview, errors);
        return errors;
    }

    private static void ValidateId(string? id, string fieldName, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            errors.Add($"Не указан {fieldName} пака.");
            return;
        }
        if (!IdPattern.IsMatch(id))
            errors.Add($"Некорректный {fieldName} пака: '{id}'. Разрешены латинские строчные буквы, цифры, '.', '_' и '-'.");
    }

    private static void ValidateVersion(string? text, string fieldName, List<string> errors, bool required)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            if (required) errors.Add($"Не указана {fieldName}.");
            return;
        }
        if (!ModVersion.TryParse(text, out _))
            errors.Add($"Некорректный формат {fieldName}: '{text}'.");
    }

    private static void ValidateDependencies(ModManifest manifest, List<string> errors)
    {
        if (manifest.Dependencies is null)
        {
            errors.Add("Список зависимостей отсутствует.");
            return;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ModDependency? dependency in manifest.Dependencies)
        {
            if (dependency is null || string.IsNullOrWhiteSpace(dependency.Id))
            {
                errors.Add("Одна из зависимостей не имеет идентификатора.");
                continue;
            }
            if (!IdPattern.IsMatch(dependency.Id))
                errors.Add($"Некорректный идентификатор зависимости: '{dependency.Id}'.");
            if (!seen.Add(dependency.Id))
                errors.Add($"Зависимость '{dependency.Id}' указана дважды.");
            if (!string.IsNullOrWhiteSpace(dependency.MinVersion)
                && !ModVersion.TryParse(dependency.MinVersion, out _))
            {
                errors.Add($"Некорректная минимальная версия зависимости '{dependency.Id}'.");
            }
        }
    }

    private static void ValidatePreview(string? preview, List<string> errors)
    {
        if (!string.IsNullOrWhiteSpace(preview) && !IsSafeRelativePath(preview))
            errors.Add($"Некорректный путь превью: '{preview}'.");
    }

    /// <summary>Проверяет, что путь относительный и не выходит за пределы каталога пака.</summary>
    public static bool IsSafeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains('\0'))
            return false;

        string normalized = path.Replace('\\', '/');
        string[] segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return false;

        foreach (string segment in segments)
        {
            if (segment is "." or "..") return false;
            if (segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
        }
        return true;
    }

    /// <summary>Проверяет range совместимости манифеста с версией приложения.</summary>
    public static bool IsAppVersionCompatible(
        ModManifest manifest, ModVersion appVersion, out string? reason)
    {
        reason = null;
        if (!string.IsNullOrWhiteSpace(manifest.AppMin))
        {
            if (!ModVersion.TryParse(manifest.AppMin, out var min))
            {
                reason = "Некорректная минимальная версия приложения в манифесте.";
                return false;
            }
            if (appVersion.CompareTo(min) < 0)
            {
                reason = $"Требуется Капри {min} или новее.";
                return false;
            }
        }

        if (!string.IsNullOrWhiteSpace(manifest.AppMax))
        {
            if (!ModVersion.TryParse(manifest.AppMax, out var max))
            {
                reason = "Некорректная максимальная версия приложения в манифесте.";
                return false;
            }
            if (appVersion.CompareTo(max) > 0)
            {
                reason = $"Совместимо только с Капри {max} и младше.";
                return false;
            }
        }
        return true;
    }
}
