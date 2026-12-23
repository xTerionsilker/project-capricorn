using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Devices.Enumeration;

namespace ProjectCapricorn.Services;

public enum DeviceCategory
{
    Mouse,
    Keyboard,
    Headphones
}

public sealed record DeviceBatteryInfo(
    string Name,
    DeviceCategory Category,
    int Percent,
    bool IsLow)
{
    public string ShortTag => Category switch
    {
        DeviceCategory.Mouse => "MSE",
        DeviceCategory.Keyboard => "KBD",
        DeviceCategory.Headphones => "HDP",
        _ => "DEV"
    };

    public string IconGlyph => Category switch
    {
        DeviceCategory.Mouse => "🖱",
        DeviceCategory.Keyboard => "⌨",
        DeviceCategory.Headphones => "🎧",
        _ => "🔋"
    };
}

public sealed record RawDeviceBatterySample(
    string Name,
    int? BatteryPercent,
    bool IsConnected,
    IReadOnlyList<string>? AepCategories = null,
    string? InstanceId = null);

public interface IDeviceBatteryService
{
    Task<IReadOnlyList<DeviceBatteryInfo>> GetConnectedDevicesAsync(int lowThresholdPercent = 20);
}

public partial class DeviceBatteryService : IDeviceBatteryService
{
    [GeneratedRegex(@"\s+(Hands-Free AG Audio|Hands-Free AG|Hands-Free|Stereo)$", RegexOptions.IgnoreCase)]
    private static partial Regex BluetoothAudioSuffixRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRunRegex();
    private const string PropBatteryPercent = "System.Devices.BatteryLifePercent";
    private const string PropIsConnected = "System.Devices.IsConnected";
    private const string PropAepIsConnected = "System.Devices.Aep.IsConnected";
    private const string PropAepCategory = "System.Devices.Aep.Category";

    private const uint DigcfPresent = 0x00000002;
    private const uint DigcfAllClasses = 0x00000004;

    private static readonly DevPropKey KeyBatteryPercentage = new(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
    private static readonly DevPropKey KeyDeviceClass = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 9);
    private static readonly DevPropKey KeyFriendlyName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    private static readonly DevPropKey KeyDeviceName = new(new Guid("B725F130-47EF-101A-A5F1-02608C9EEBAC"), 10);

    private static readonly SearchValues<string> MouseNameTokens = SearchValues.Create(
        ["mouse", "мышь", "мышка", "mx master", "mx anywhere", "pebble", "magic mouse", "superlight", "viper", "deathadder", "basilisk", "orochi", "aerox", "g pro"],
        StringComparison.OrdinalIgnoreCase);

    private static readonly SearchValues<string> KeyboardNameTokens = SearchValues.Create(
        ["keyboard", "клавиатур", "клава", "keychron", "anne pro", "nuphy", "mx keys", "k380", "k780", "rk61", "royal kludge", "magic keyboard", "hhkb"],
        StringComparison.OrdinalIgnoreCase);

    private static readonly SearchValues<string> HeadphoneNameTokens = SearchValues.Create(
        ["headphone", "headset", "hands-free", "earbud", "airpods", "freebuds", "buds", "wh-1000", "wf-1000", "qc35", "qc45", "arctis", "barracuda", "jbl", "marshall", "sennheiser", "soundcore", "sony", "bose", "beats", "edifier", "наушник", "гарнитур"],
        StringComparison.OrdinalIgnoreCase);

    private static readonly string[] RequestedProperties =
    [
        PropBatteryPercent,
        PropIsConnected,
        PropAepIsConnected,
        PropAepCategory
    ];

    public Task<IReadOnlyList<DeviceBatteryInfo>> GetConnectedDevicesAsync(int lowThresholdPercent = 20) =>
        Task.Run(async () =>
        {
            var setup = new List<RawDeviceBatterySample>();
            var endpoints = new List<RawDeviceBatterySample>();
            Task query = CollectFromKindAsync(DeviceInformationKind.AssociationEndpoint, endpoints);
            CollectFromSetupApi(setup);
            await query.ConfigureAwait(false);
            return BuildDeviceList(setup.Concat(endpoints), lowThresholdPercent);
        });

    private static void CollectFromSetupApi(List<RawDeviceBatterySample> target)
    {
        IntPtr devInfoSet = SetupDiGetClassDevsW(IntPtr.Zero, null, IntPtr.Zero, DigcfPresent | DigcfAllClasses);
        if (devInfoSet == IntPtr.Zero || devInfoSet == new IntPtr(-1)) return;

        try
        {
            var devInfo = new SpDevInfoData { CbSize = (uint)Marshal.SizeOf<SpDevInfoData>() };
            uint index = 0;
            byte[] buffer = new byte[512];
            char[] idBuffer = new char[512];

            while (SetupDiEnumDeviceInfo(devInfoSet, index++, ref devInfo))
            {
                int? battery = TryGetDeviceBatteryPercent(devInfoSet, ref devInfo, buffer);
                if (battery == null) continue;

                string? name = TryGetDeviceStringProperty(devInfoSet, ref devInfo, in KeyFriendlyName, buffer)
                    ?? TryGetDeviceStringProperty(devInfoSet, ref devInfo, in KeyDeviceName, buffer);
                if (string.IsNullOrWhiteSpace(name)) continue;

                string? instanceId = null;
                if (SetupDiGetDeviceInstanceIdW(devInfoSet, ref devInfo, idBuffer, idBuffer.Length, out _))
                {
                    int nulIdx = Array.IndexOf(idBuffer, '\0');
                    instanceId = new string(idBuffer, 0, nulIdx >= 0 ? nulIdx : idBuffer.Length);
                }

                string? deviceClass = TryGetDeviceStringProperty(devInfoSet, ref devInfo, in KeyDeviceClass, buffer);
                string[]? categories = string.IsNullOrWhiteSpace(deviceClass) ? null : [deviceClass];

                target.Add(new RawDeviceBatterySample(name, battery, true, categories, instanceId));
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(devInfoSet);
        }
    }

    private static async Task CollectFromKindAsync(DeviceInformationKind kind, List<RawDeviceBatterySample> target)
    {
        try
        {
            var devices = await DeviceInformation.FindAllAsync(string.Empty, RequestedProperties, kind);
            foreach (var dev in devices)
            {
                if (string.IsNullOrWhiteSpace(dev.Name)) continue;
                int? battery = TryReadBatteryPercent(dev.Properties);
                if (battery == null) continue;

                bool connected = TryReadBool(dev.Properties, PropIsConnected)
                    ?? TryReadBool(dev.Properties, PropAepIsConnected)
                    ?? true;

                IReadOnlyList<string>? categories = dev.Properties.TryGetValue(PropAepCategory, out object? rawCat)
                    ? ExtractStringList(rawCat)
                    : null;

                target.Add(new RawDeviceBatterySample(dev.Name.Trim(), battery, connected, categories));
            }
        }
        catch
        {
            // Игнорируем недоступность WinRT перечисления в отдельных окружениях
        }
    }

    public static IReadOnlyList<DeviceBatteryInfo> BuildDeviceList(
        IEnumerable<RawDeviceBatterySample> samples,
        int lowThresholdPercent)
    {
        int threshold = Math.Clamp(lowThresholdPercent, 1, 99);
        var byKey = new Dictionary<string, DeviceBatteryInfo>(StringComparer.OrdinalIgnoreCase);

        foreach (var sample in samples)
        {
            if (!sample.IsConnected || sample.BatteryPercent is null) continue;
            if (sample.BatteryPercent.Value < 0 || sample.BatteryPercent.Value > 100) continue;
            if (string.IsNullOrWhiteSpace(sample.Name)) continue;

            DeviceCategory? category = ClassifyDevice(sample.Name, sample.AepCategories, sample.InstanceId);
            if (category == null) continue;

            string cleanName = CleanDisplayName(sample.Name);
            int percent = Math.Clamp(sample.BatteryPercent.Value, 0, 100);
            string key = $"{category.Value}:{NormalizeDeviceKey(cleanName)}";

            var info = new DeviceBatteryInfo(
                cleanName,
                category.Value,
                percent,
                percent <= threshold);

            if (!byKey.TryGetValue(key, out var existing) || info.Percent < existing.Percent)
            {
                byKey[key] = info;
            }
        }

        return byKey.Values
            .OrderBy(d => d.Category)
            .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static DeviceCategory? ClassifyDevice(
        string name,
        IEnumerable<string>? aepCategories = null,
        string? instanceId = null)
    {
        if (!string.IsNullOrEmpty(instanceId)
            && (instanceId.Contains("0000111E", StringComparison.OrdinalIgnoreCase)
                || instanceId.Contains("0000110B", StringComparison.OrdinalIgnoreCase)
                || instanceId.Contains("00001108", StringComparison.OrdinalIgnoreCase)))
        {
            return DeviceCategory.Headphones;
        }

        if (aepCategories != null)
        {
            foreach (string cat in aepCategories)
            {
                if (cat.Contains("Mouse", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Mouse;
                if (cat.Contains("Keyboard", StringComparison.OrdinalIgnoreCase)) return DeviceCategory.Keyboard;
                if (cat.Contains("Headphone", StringComparison.OrdinalIgnoreCase)
                    || cat.Contains("Headset", StringComparison.OrdinalIgnoreCase)
                    || cat.Contains("Audio", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(cat, "MEDIA", StringComparison.OrdinalIgnoreCase))
                {
                    return DeviceCategory.Headphones;
                }
            }
        }

        if (name.AsSpan().ContainsAny(MouseNameTokens)) return DeviceCategory.Mouse;
        if (name.AsSpan().ContainsAny(KeyboardNameTokens)) return DeviceCategory.Keyboard;
        if (name.AsSpan().ContainsAny(HeadphoneNameTokens)) return DeviceCategory.Headphones;

        return null;
    }

    public static string CleanDisplayName(string name)
    {
        string cleaned = BluetoothAudioSuffixRegex().Replace(name.Trim(), string.Empty);
        return string.IsNullOrWhiteSpace(cleaned) ? name.Trim() : cleaned.Trim();
    }

    private static string NormalizeDeviceKey(string name) =>
        WhitespaceRunRegex().Replace(name.Trim().ToLowerInvariant(), " ");

    private static int? TryReadBatteryPercent(IReadOnlyDictionary<string, object> props, string key = PropBatteryPercent)
    {
        if (!props.TryGetValue(key, out object? raw) || raw == null) return null;
        return raw switch
        {
            byte b => b,
            int i => i,
            uint u => (int)u,
            short s => s,
            _ => int.TryParse(raw.ToString(), out int parsed) ? parsed : null
        };
    }

    private static bool? TryReadBool(IReadOnlyDictionary<string, object> props, string key)
    {
        if (!props.TryGetValue(key, out object? raw) || raw == null) return null;
        return raw is bool b ? b : bool.TryParse(raw.ToString(), out bool parsed) ? parsed : null;
    }

    private static IReadOnlyList<string>? ExtractStringList(object? raw) => raw switch
    {
        string[] arr => arr,
        IEnumerable<string> seq => seq.ToList(),
        string s => [s],
        _ => null
    };

    private static int? TryGetDeviceBatteryPercent(IntPtr devInfoSet, ref SpDevInfoData devInfo, byte[] buffer)
    {
        if (!SetupDiGetDevicePropertyW(devInfoSet, ref devInfo, in KeyBatteryPercentage, out uint propType, buffer, (uint)buffer.Length, out uint requiredSize, 0))
            return null;

        // DEVPROP_TYPE_BYTE (3) or DEVPROP_TYPE_UINT32 (7) / DEVPROP_TYPE_INT32 (6)
        if (propType == 3 && requiredSize >= 1) return buffer[0];
        if ((propType == 6 || propType == 7) && requiredSize >= 4) return BitConverter.ToInt32(buffer, 0);
        return requiredSize >= 1 ? buffer[0] : null;
    }

    private static string? TryGetDeviceStringProperty(IntPtr devInfoSet, ref SpDevInfoData devInfo, in DevPropKey key, byte[] buffer)
    {
        if (!SetupDiGetDevicePropertyW(devInfoSet, ref devInfo, in key, out uint propType, buffer, (uint)buffer.Length, out uint requiredSize, 0))
            return null;

        if (propType != 18 || requiredSize < 2) return null; // DEVPROP_TYPE_STRING = 18
        return Encoding.Unicode.GetString(buffer, 0, (int)requiredSize).TrimEnd('\0').Trim();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DevPropKey(Guid fmtid, uint pid)
    {
        public Guid FmtId = fmtid;
        public uint Pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevInfoData
    {
        public uint CbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SpDevInfoData deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        in DevPropKey propertyKey,
        out uint propertyType,
        byte[] propertyBuffer,
        uint propertyBufferSize,
        out uint requiredSize,
        uint flags);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInstanceIdW(
        IntPtr deviceInfoSet,
        ref SpDevInfoData deviceInfoData,
        [Out] char[] deviceInstanceId,
        int deviceInstanceIdSize,
        out int requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
}
