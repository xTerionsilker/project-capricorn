using System.Collections.Frozen;
using NAudio.CoreAudioApi;

namespace ProjectCapricorn.Services;

public interface ISystemVolumeService
{
    int GetVolumePercent();
    bool IsMuted();
    void SetMute(bool mute);
    int SetVolume(int percent);
    int ChangeVolume(int deltaPercent);
}

public sealed class SystemVolumeService : ISystemVolumeService
{
    private static readonly FrozenDictionary<string, int> RussianNumberWords =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["ноль"] = 0,
        ["нуль"] = 0,
        ["один"] = 1,
        ["одна"] = 1,
        ["два"] = 2,
        ["две"] = 2,
        ["три"] = 3,
        ["четыре"] = 4,
        ["пять"] = 5,
        ["шесть"] = 6,
        ["семь"] = 7,
        ["восемь"] = 8,
        ["девять"] = 9,
        ["десять"] = 10,
        ["одиннадцать"] = 11,
        ["двенадцать"] = 12,
        ["тринадцать"] = 13,
        ["четырнадцать"] = 14,
        ["пятнадцать"] = 15,
        ["шестнадцать"] = 16,
        ["семнадцать"] = 17,
        ["восемнадцать"] = 18,
        ["девятнадцать"] = 19,
        ["двадцать"] = 20,
        ["тридцать"] = 30,
        ["сорок"] = 40,
        ["пятьдесят"] = 50,
        ["шестьдесят"] = 60,
        ["семьдесят"] = 70,
        ["восемьдесят"] = 80,
        ["девяносто"] = 90,
        ["сто"] = 100
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public int GetVolumePercent()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100f);
    }

    public bool IsMuted()
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return device.AudioEndpointVolume.Mute;
    }

    public void SetMute(bool mute)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        device.AudioEndpointVolume.Mute = mute;
    }

    public int SetVolume(int percent)
    {
        int clamped = Math.Clamp(percent, 0, 100);
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        device.AudioEndpointVolume.MasterVolumeLevelScalar = clamped / 100f;
        return clamped;
    }

    public int ChangeVolume(int deltaPercent)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        int current = (int)Math.Round(device.AudioEndpointVolume.MasterVolumeLevelScalar * 100f);
        int target = Math.Clamp(current + deltaPercent, 0, 100);
        device.AudioEndpointVolume.MasterVolumeLevelScalar = target / 100f;
        return target;
    }

    public static bool TryParsePercent(string? raw, out int percent)
    {
        percent = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        string cleaned = raw.Trim()
            .TrimEnd('%')
            .Replace("процентов", "", StringComparison.OrdinalIgnoreCase)
            .Replace("процента", "", StringComparison.OrdinalIgnoreCase)
            .Replace("процент", "", StringComparison.OrdinalIgnoreCase)
            .Trim();

        if (int.TryParse(cleaned, out int numeric))
        {
            if (numeric < 0 || numeric > 100) return false;
            percent = numeric;
            return true;
        }

        string[] parts = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Length > 2) return false;

        int sum = 0;
        foreach (string part in parts)
        {
            if (!RussianNumberWords.TryGetValue(part, out int value))
            {
                return false;
            }
            sum += value;
        }

        if (sum < 0 || sum > 100) return false;
        percent = sum;
        return true;
    }
}