using System.Diagnostics;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Health;
using SwordFish.Core.Models;
using SwordFish.Core.Scanners;

namespace SwordFish.Core;

public sealed record FullScanResult
{
    public required OsSnapshot OperatingSystem { get; init; }

    public required IReadOnlyList<DriveSnapshot> Drives { get; init; }

    public required MemorySnapshot Memory { get; init; }

    public required TimeSpan Uptime { get; init; }

    public required IReadOnlyList<StartupItem> StartupItems { get; init; }

    public required IReadOnlyList<JunkCategory> Junk { get; init; }

    public required IReadOnlyList<RegistryFinding> RegistryFindings { get; init; }

    public required IReadOnlyList<string> PendingRebootReasons { get; init; }

    public required HealthReport Health { get; init; }

    public required TimeSpan Duration { get; init; }

    public required DateTimeOffset CompletedAt { get; init; }
}

/// <summary>Runs every read-only scanner and scores the result.</summary>
public sealed class SystemScanService(
    ISystemInfoProvider systemInfo,
    StartupScanner startupScanner,
    JunkScanner junkScanner,
    RegistryScanner registryScanner,
    PendingRebootDetector rebootDetector)
{
    public StartupScanner Startup => startupScanner;

    public JunkScanner Junk => junkScanner;

    public RegistryScanner Registry => registryScanner;

    public async Task<FullScanResult> ScanAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
    {
        var watch = Stopwatch.StartNew();

        progress?.Report("Reading system information…");
        var os = systemInfo.GetOperatingSystem();
        var drives = systemInfo.GetFixedDrives();
        var memory = systemInfo.GetMemory();
        var uptime = systemInfo.GetUptime();
        var reboot = rebootDetector.GetReasons();

        progress?.Report("Checking startup apps…");
        var startup = await Task.Run(startupScanner.Scan, cancellationToken).ConfigureAwait(false);

        progress?.Report("Measuring junk files…");
        var junk = await Task.Run(() => junkScanner.Scan(cancellationToken), cancellationToken).ConfigureAwait(false);

        progress?.Report("Scanning the registry…");
        var registry = await Task.Run(() => registryScanner.Scan(cancellationToken), cancellationToken).ConfigureAwait(false);

        var health = HealthScorer.Score(new HealthInputs
        {
            Drives = drives,
            Memory = memory,
            Uptime = uptime,
            EnabledStartupItems = startup.Count(s => s.IsEnabled && s.Source != StartupSource.RegistryRunOnce),
            BrokenStartupItems = startup.Count(s => s.IsBroken),
            ReclaimableJunkBytes = junk.Sum(j => j.ReclaimableBytes),
            RegistryFindings = registry.Count,
            PendingRebootReasons = reboot,
        });

        progress?.Report("Scan complete.");
        return new FullScanResult
        {
            OperatingSystem = os,
            Drives = drives,
            Memory = memory,
            Uptime = uptime,
            StartupItems = startup,
            Junk = junk,
            RegistryFindings = registry,
            PendingRebootReasons = reboot,
            Health = health,
            Duration = watch.Elapsed,
            CompletedAt = DateTimeOffset.Now,
        };
    }
}
