namespace SwordFish.Core.Abstractions;

public sealed record DriveSnapshot(string Name, string Label, string Format, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;

    public double FreeFraction => TotalBytes <= 0 ? 0 : (double)FreeBytes / TotalBytes;
}

public sealed record MemorySnapshot(long TotalBytes, long AvailableBytes)
{
    public double LoadFraction => TotalBytes <= 0 ? 0 : 1 - (double)AvailableBytes / TotalBytes;
}

public sealed record OsSnapshot(string ProductName, string DisplayVersion, string Build, string MachineName, int ProcessorCount);

/// <summary>Live machine facts for the health dashboard.</summary>
public interface ISystemInfoProvider
{
    IReadOnlyList<DriveSnapshot> GetFixedDrives();

    MemorySnapshot GetMemory();

    TimeSpan GetUptime();

    OsSnapshot GetOperatingSystem();
}
