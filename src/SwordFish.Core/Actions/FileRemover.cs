using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Actions;

public enum RemovalMode
{
    RecycleBin,
    Permanent,
}

/// <param name="File">The file as the scan saw it.</param>
/// <param name="Copies">For a duplicate, every file in its group. One copy that isn't being removed must still be there.</param>
public sealed record FileRemoval(FileEntry File, IReadOnlyList<FileEntry>? Copies = null);

public sealed record FileRemovalFailure(string Path, string Reason);

/// <param name="NotRecycled">Files meant for the Recycle Bin that Windows deleted for good, after asking.</param>
public sealed record FileRemovalResult(IReadOnlyList<FileEntry> Removed, IReadOnlyList<FileRemovalFailure> Failures, int NotRecycled = 0)
{
    public long RemovedBytes => Removed.Sum(f => f.Length);
}

/// <summary>
/// Deletes files the person picked on the large and duplicate file pages. These files aren't quarantined:
/// the person chooses between the Recycle Bin and deleting for good. A file is kept if it is protected, if it
/// changed since the scan, or if it is the last copy of a duplicate.
/// </summary>
public sealed class FileRemover(IFileInventory inventory, IFileDeleter deleter, FileGuard guard)
{
    public Task<FileRemovalResult> RemoveAsync(IReadOnlyList<FileRemoval> removals, RemovalMode mode, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Remove(removals, mode, progress, cancellationToken), cancellationToken);

    private FileRemovalResult Remove(IReadOnlyList<FileRemoval> removals, RemovalMode mode, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var selected = removals.Select(r => r.File.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = new List<FileEntry>();
        var failures = new List<FileRemovalFailure>();
        var notRecycled = 0;
        for (var i = 0; i < removals.Count; i++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break; // report what was already removed
            }

            var removal = removals[i];
            progress?.Report($"Deleting {i + 1:N0} of {removals.Count:N0}…");
            if (ReasonToKeep(removal, selected) is { } reason)
            {
                failures.Add(new(removal.File.Path, reason));
                continue;
            }

            try
            {
                if (mode == RemovalMode.Permanent)
                {
                    deleter.DeletePermanently(removal.File.Path);
                }
                else if (!deleter.MoveToRecycleBin(removal.File.Path))
                {
                    notRecycled++;
                }

                removed.Add(removal.File);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failures.Add(new(removal.File.Path, ex is UnauthorizedAccessException ? "it is read-only or you don't have permission" : ex.Message));
            }
        }

        return new FileRemovalResult(removed, failures, notRecycled);
    }

    private string? ReasonToKeep(FileRemoval removal, HashSet<string> selected)
    {
        if (guard.IsProtected(removal.File.Path))
        {
            return "it belongs to Windows or an installed program";
        }

        if (inventory.Get(removal.File.Path) is not { } current)
        {
            return "it is no longer there";
        }

        if (current != removal.File)
        {
            return "it changed since the scan";
        }

        if (removal.Copies is { } copies && !copies.Any(c => !selected.Contains(c.Path) && inventory.Get(c.Path) == c))
        {
            return "no other copy would be left";
        }

        return null;
    }
}
