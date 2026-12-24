using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Scanners;

/// <param name="Copies">Files with identical content. The first is the one suggested to keep.</param>
public sealed record DuplicateGroup(long Length, IReadOnlyList<FileEntry> Copies)
{
    /// <summary>Space freed by keeping a single copy.</summary>
    public long WastedBytes => Length * (Copies.Count - 1);
}

/// <param name="Groups">Groups that waste the most space first.</param>
public sealed record DuplicateFileResult(IReadOnlyList<DuplicateGroup> Groups, int FilesChecked)
{
    public long WastedBytes => Groups.Sum(g => g.WastedBytes);
}

/// <summary>
/// Finds files with identical content. Only files of equal size are read: first their opening bytes, then,
/// if those match, the whole file. Names and dates never make two files duplicates. Read-only.
/// </summary>
public sealed class DuplicateFileFinder(IFileInventory inventory, FileGuard guard)
{
    public const long DefaultMinimumBytes = 1024 * 1024;

    internal const long OpeningBytes = 64 * 1024;

    public Task<DuplicateFileResult> FindAsync(string root, long minimumBytes = DefaultMinimumBytes, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Find(root, minimumBytes, progress, cancellationToken), cancellationToken);

    private DuplicateFileResult Find(string root, long minimumBytes, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var throttle = new ProgressThrottle(progress);
        var bySize = new Dictionary<long, List<FileEntry>>();
        var seen = 0;
        if (!guard.IsProtected(root))
        {
            foreach (var file in inventory.EnumerateFiles(root, d => guard.IsProtected(d) || FileGuard.IsAppManagedFolder(d)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                seen++;
                throttle.Report(() => $"Checked {seen:N0} files…");
                if (file.Length < Math.Max(1, minimumBytes) || guard.IsProtected(file.Path))
                {
                    continue;
                }

                if (!bySize.TryGetValue(file.Length, out var sameSize))
                {
                    bySize[file.Length] = sameSize = [];
                }

                sameSize.Add(file);
            }
        }

        var candidates = bySize.Values.Where(g => g.Count > 1).OrderByDescending(g => g[0].Length).ToList();
        var total = candidates.Sum(g => g.Count);
        var compared = 0;
        var groups = new List<DuplicateGroup>();
        foreach (var sameSize in candidates)
        {
            var length = sameSize[0].Length;

            // Read each file's details before its content: if it is edited later, the date no longer matches and it won't be deleted.
            var files = WithoutHardLinks(sameSize.Select(f => inventory.Get(f.Path)).OfType<FileEntry>().Where(f => f.Length == length));
            foreach (var sameStart in SplitByHash(files, OpeningBytes))
            {
                var same = length <= OpeningBytes ? [sameStart] : SplitByHash(sameStart, null);
                groups.AddRange(same.Select(g => new DuplicateGroup(length, SuggestedOrder(g))));
            }

            compared += sameSize.Count;
        }

        return new DuplicateFileResult(groups.OrderByDescending(g => g.WastedBytes).ThenBy(g => g.Copies[0].Path, StringComparer.OrdinalIgnoreCase).ToList(), seen);

        List<List<FileEntry>> SplitByHash(List<FileEntry> files, long? maxBytes)
        {
            if (files.Count < 2)
            {
                return [];
            }

            var byHash = new Dictionary<string, List<FileEntry>>();
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throttle.Report(() => $"Comparing files: {compared:N0} of {total:N0}…");
                if (inventory.Hash(file.Path, maxBytes, cancellationToken) is not { } hash)
                {
                    continue; // unreadable, so it can't be shown to be a copy
                }

                if (!byHash.TryGetValue(hash, out var sameHash))
                {
                    byHash[hash] = sameHash = [];
                }

                sameHash.Add(file);
            }

            return byHash.Values.Where(g => g.Count > 1).ToList();
        }
    }

    /// <summary>Two names for the same data on disk aren't copies: deleting one frees nothing.</summary>
    private List<FileEntry> WithoutHardLinks(IEnumerable<FileEntry> files)
    {
        var known = new HashSet<string>();
        return files.Where(f => inventory.GetIdentity(f.Path) is not { } id || known.Add(id)).ToList();
    }

    /// <summary>Best copy to keep first: outside Downloads, then the oldest, then the shortest path ("photo.jpg" before "photo (1).jpg").</summary>
    private static List<FileEntry> SuggestedOrder(IEnumerable<FileEntry> copies) => copies
        .OrderBy(f => f.Path.Contains(@"\Downloads\", StringComparison.OrdinalIgnoreCase))
        .ThenBy(f => f.LastWriteTimeUtc)
        .ThenBy(f => f.Path.Length)
        .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
        .ToList();
}
