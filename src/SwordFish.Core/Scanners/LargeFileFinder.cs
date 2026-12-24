using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Scanners;

/// <param name="Files">The largest files, biggest first.</param>
public sealed record LargeFileResult(IReadOnlyList<FileEntry> Files, int FilesChecked);

/// <summary>Finds the largest files under a folder. Read-only.</summary>
public sealed class LargeFileFinder(IFileInventory inventory, FileGuard guard)
{
    public const int DefaultCount = 20;

    public Task<LargeFileResult> FindAsync(string root, int count = DefaultCount, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Find(root, count, progress, cancellationToken), cancellationToken);

    private LargeFileResult Find(string root, int count, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var throttle = new ProgressThrottle(progress);
        var largest = new PriorityQueue<FileEntry, long>(); // smallest on top, so it is the one pushed out
        var seen = 0;
        if (!guard.IsProtected(root))
        {
            foreach (var file in inventory.EnumerateFiles(root, guard.IsProtected))
            {
                cancellationToken.ThrowIfCancellationRequested();
                seen++;
                throttle.Report(() => $"Checked {seen:N0} files…");
                if (file.Length == 0 || guard.IsProtected(file.Path))
                {
                    continue;
                }

                if (largest.Count < count)
                {
                    largest.Enqueue(file, file.Length);
                }
                else if (file.Length > largest.Peek().Length)
                {
                    largest.EnqueueDequeue(file, file.Length);
                }
            }
        }

        // Folder listings can lag behind the file itself, so read each result again.
        var files = largest.UnorderedItems.Select(i => inventory.Get(i.Element.Path)).OfType<FileEntry>()
            .OrderByDescending(f => f.Length).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList();
        return new LargeFileResult(files, seen);
    }
}
