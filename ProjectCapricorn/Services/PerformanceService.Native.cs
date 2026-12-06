using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ProjectCapricorn.Services;

public sealed partial class PerformanceService
{
    private const string SystemDrive = "C:\\";
    private const double BytesPerGb = 1073741824.0;

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetDiskFreeSpaceExW(
        string directory, out ulong freeAvailable, out ulong totalBytes, out ulong totalFree);

    private static (double Percent, double UsedGb, double TotalGb) ReadMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return (0, 0, 0);

        double total = status.TotalPhys / BytesPerGb;
        double available = status.AvailPhys / BytesPerGb;
        return (status.MemoryLoad, Math.Max(0, total - available), total);
    }

    private static (double Percent, double UsedGb, double TotalGb) ReadDisk()
    {
        if (!GetDiskFreeSpaceExW(SystemDrive, out _, out ulong total, out ulong free)) return (0, 0, 0);
        if (total == 0) return (0, 0, 0);

        double totalGb = total / BytesPerGb;
        double usedGb = (total - free) / BytesPerGb;
        return (CalculateUsagePercent(total - free, total), usedGb, totalGb);
    }

    private (double Download, double Upload) ReadNetworkRates()
    {
        long received = 0;
        long sent = 0;
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                IPv4InterfaceStatistics stats = nic.GetIPv4Statistics();
                received += stats.BytesReceived;
                sent += stats.BytesSent;
            }
        }
        catch
        {
            return (0, 0);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (_lastNetwork is null)
        {
            _lastNetwork = (received, sent, now);
            return (0, 0);
        }

        var previous = _lastNetwork.Value;
        double seconds = (now - previous.At).TotalSeconds;
        _lastNetwork = (received, sent, now);
        if (seconds <= 0) return (0, 0);

        return (
            CalculateKbps(received - previous.Received, seconds),
            CalculateKbps(sent - previous.Sent, seconds));
    }
}
