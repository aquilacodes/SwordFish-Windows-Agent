using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

[SupportedOSPlatform("windows")]
public sealed partial class WindowsSystemInfo(IRegistryReader registry) : ISystemInfoProvider
{
    private const string CurrentVersionKey = @"Software\Microsoft\Windows NT\CurrentVersion";

    public IReadOnlyList<DriveSnapshot> GetFixedDrives() =>
        DriveInfo.GetDrives()
            .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
            .Select(d => new DriveSnapshot(d.Name, d.VolumeLabel, d.DriveFormat, d.TotalSize, d.AvailableFreeSpace))
            .ToList();

    public MemorySnapshot GetMemory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref status)
            ? new MemorySnapshot((long)status.TotalPhys, (long)status.AvailPhys)
            : new MemorySnapshot(0, 0);
    }

    public TimeSpan GetUptime() => TimeSpan.FromMilliseconds(Environment.TickCount64);

    public OsSnapshot GetOperatingSystem()
    {
        var product = registry.GetValue(Hive.LocalMachine, CurrentVersionKey, "ProductName") as string ?? "Windows";
        var build = registry.GetValue(Hive.LocalMachine, CurrentVersionKey, "CurrentBuildNumber") as string ?? Environment.OSVersion.Version.Build.ToString();
        var ubr = registry.GetValue(Hive.LocalMachine, CurrentVersionKey, "UBR") is int u ? $".{u}" : "";

        // Windows 11 still reports "Windows 10" in ProductName; build 22000+ is Windows 11.
        if (int.TryParse(build, out var buildNumber) && buildNumber >= 22000)
        {
            product = product.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
        }

        var display = registry.GetValue(Hive.LocalMachine, CurrentVersionKey, "DisplayVersion") as string ?? "";
        return new OsSnapshot(product, display, build + ubr, Environment.MachineName, Environment.ProcessorCount);
    }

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

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
