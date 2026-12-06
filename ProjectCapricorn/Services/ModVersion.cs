using System;
using System.Globalization;

namespace ProjectCapricorn.Services;

/// <summary>Простая версия вида X.Y.Z с поддержкой префиксных/постфиксных меток сборки.</summary>
public readonly record struct ModVersion(int Major, int Minor, int Patch, bool IsPrerelease)
    : IComparable<ModVersion>
{
    /// <summary>Разбирает версию. Суффикс "release" считается стабильной сборкой.</summary>
    public static bool TryParse(string? text, out ModVersion version)
    {
        version = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        string value = text.Trim();
        int buildMetadata = value.IndexOf('+');
        if (buildMetadata >= 0) value = value[..buildMetadata];

        int dash = value.IndexOf('-');
        string numericPart = dash >= 0 ? value[..dash] : value;
        string? suffix = dash >= 0 ? value[(dash + 1)..] : null;

        string[] parts = numericPart.Split('.');
        if (parts.Length is < 1 or > 3) return false;

        int[] numbers = new int[3];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                return false;
        }

        version = new ModVersion(numbers[0], numbers[1], numbers[2],
            !string.IsNullOrWhiteSpace(suffix) && !suffix.Equals("release", StringComparison.OrdinalIgnoreCase));
        return true;
    }

    /// <summary>Сравнивает версии по числовым частям, стабильная сборка старше префиксной.</summary>
    public int CompareTo(ModVersion other)
    {
        int result = Major.CompareTo(other.Major);
        if (result != 0) return result;
        result = Minor.CompareTo(other.Minor);
        if (result != 0) return result;
        result = Patch.CompareTo(other.Patch);
        if (result != 0) return result;
        return other.IsPrerelease.CompareTo(IsPrerelease);
    }

    public override string ToString() =>
        $"{Major}.{Minor}.{Patch}" + (IsPrerelease ? "-pre" : string.Empty);
}
