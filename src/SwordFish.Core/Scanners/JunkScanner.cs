using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;

namespace SwordFish.Core.Scanners;

/// <summary>Measures temporary files, caches and crash dumps. Read-only.</summary>
public sealed class JunkScanner(IFileSystem fileSystem, IKnownFolders folders, TimeProvider? clock = null)
{
    /// <summary>Files newer than this may still be in use, so they are not counted as reclaimable.</summary>
    public static readonly TimeSpan MinimumAge = TimeSpan.FromHours(24);

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    private sealed record Definition(string Id, string Name, string Description, string?[] Paths, string Pattern, bool RequiresAdmin);

    public IReadOnlyList<JunkCategory> Scan(CancellationToken cancellationToken = default)
    {
        var results = new List<JunkCategory>();
        foreach (var definition in Definitions())
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.Add(Measure(definition, cancellationToken));
        }

        return results;
    }

    private IEnumerable<Definition> Definitions()
    {
        var windows = folders.WindowsDirectory;
        var local = folders.LocalAppData;
        var programData = folders.ProgramData;

        yield return new("user-temp", "Your temporary files",
            "Files apps leave behind in your %TEMP% folder.",
            [folders.UserTemp], "*", false);
        yield return new("windows-temp", "Windows temporary files",
            "Temporary files written by Windows and installers.",
            [Combine(windows, "Temp")], "*", true);
        yield return new("update-cache", "Windows Update download cache",
            "Update packages that were already downloaded and installed.",
            [Combine(windows, @"SoftwareDistribution\Download")], "*", true);
        yield return new("thumbnail-cache", "Thumbnail cache",
            "Picture previews Explorer rebuilds on demand.",
            [Combine(local, @"Microsoft\Windows\Explorer")], "thumbcache_*.db", false);
        yield return new("crash-dumps", "Crash dumps",
            "Memory dumps written when apps crashed.",
            [Combine(local, "CrashDumps"), Combine(windows, "Minidump")], "*", false);
        yield return new("error-reports", "Windows error reports",
            "Problem reports queued or archived by Windows Error Reporting.",
            [Combine(programData, @"Microsoft\Windows\WER\ReportArchive"),
             Combine(programData, @"Microsoft\Windows\WER\ReportQueue"),
             Combine(local, @"Microsoft\Windows\WER\ReportArchive"),
             Combine(local, @"Microsoft\Windows\WER\ReportQueue")], "*", false);
        yield return new("delivery-optimization", "Delivery Optimization cache",
            "Update pieces Windows shares with other PCs.",
            [Combine(windows, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache")], "*", true);
    }

    private JunkCategory Measure(Definition definition, CancellationToken cancellationToken)
    {
        var cutoff = _clock.GetUtcNow().UtcDateTime - MinimumAge;
        var paths = definition.Paths.Where(p => !string.IsNullOrEmpty(p)).Select(p => p!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        int count = 0, reclaimableCount = 0;
        long bytes = 0, reclaimableBytes = 0;
        foreach (var path in paths.Where(fileSystem.DirectoryExists))
        {
            foreach (var file in fileSystem.EnumerateFiles(path, definition.Pattern, recursive: true))
            {
                cancellationToken.ThrowIfCancellationRequested();
                count++;
                bytes += file.Length;
                if (file.LastWriteTimeUtc <= cutoff)
                {
                    reclaimableCount++;
                    reclaimableBytes += file.Length;
                }
            }
        }

        return new JunkCategory
        {
            Id = definition.Id,
            Name = definition.Name,
            Description = definition.Description,
            Paths = paths,
            FileCount = count,
            TotalBytes = bytes,
            ReclaimableFileCount = reclaimableCount,
            ReclaimableBytes = reclaimableBytes,
            RequiresAdmin = definition.RequiresAdmin,
        };
    }

    private static string? Combine(string? root, string relative) =>
        string.IsNullOrEmpty(root) ? null : Path.Join(root, relative).Replace('/', '\\');
}
