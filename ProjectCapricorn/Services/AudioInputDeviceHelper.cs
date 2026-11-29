using System;
using System.Collections.Generic;
using NAudio.Wave;

namespace ProjectCapricorn.Services;

public sealed record AudioInputDeviceInfo(int DeviceIndex, string ProductName);

public static class AudioInputDeviceHelper
{
    public static IReadOnlyList<AudioInputDeviceInfo> GetInputDevices()
    {
        int count = WaveIn.DeviceCount;
        var list = new List<AudioInputDeviceInfo>(count);
        for (int i = 0; i < count; i++)
        {
            var caps = WaveIn.GetCapabilities(i);
            list.Add(new AudioInputDeviceInfo(i, caps.ProductName.Trim()));
        }
        return list;
    }

    public static int ResolveDeviceIndex(string? savedProductName, IReadOnlyList<AudioInputDeviceInfo>? devices = null)
    {
        var available = devices ?? GetInputDevices();
        if (available.Count == 0 || string.IsNullOrWhiteSpace(savedProductName))
            return 0;

        foreach (var dev in available)
        {
            if (string.Equals(dev.ProductName, savedProductName, StringComparison.OrdinalIgnoreCase))
                return dev.DeviceIndex;
        }
        return 0;
    }
}
