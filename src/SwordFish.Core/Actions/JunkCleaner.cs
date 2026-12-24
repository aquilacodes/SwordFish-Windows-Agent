using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;
using SwordFish.Core.Scanners;

namespace SwordFish.Core.Actions;

public sealed record JunkCleanupResult(int MovedFiles, long MovedBytes, int SkippedFiles, QuarantineBatch? Batch);

/// <summary>
/// Moves reclaimable junk files into the <see cref="Quarantine"/>. Only files under the
/// category's own folders that are older than <see cref="JunkScanner.MinimumAge"/> are moved;
/// files in use are skipped. A restore point would not help here (System Restore doesn't keep
/// temp files), so the quarantine is the backup.
/// </summary>
public sealed class JunkCleaner(IFileSystem fileSystem, IFileOperations files, Quarantine quarantine, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public Task<JunkCleanupResult> CleanAsync(IReadOnlyList<JunkCategory> categories, IProgress<string>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => Clean(categories, progress, cancellationToken), cancellationToken);

    private JunkCleanupResult Clean(IReadOnlyList<JunkCategory> categories, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        var cutoff = _clock.GetUtcNow().UtcDateTime - JunkScanner.MinimumAge;
        var folder = quarantine.NewBatchFolder();
        var moved = new List<QuarantinedFile>();
        var skipped = 0;
        var description = string.Join(", ", categories.Select(c => c.Name));
        var createdAt = _clock.GetLocalNow();
        QuarantineJournal? journal = null;
        try
        {
            MoveAll();
            if (moved.Count == 0)
            {
                return new JunkCleanupResult(0, 0, skipped, null);
            }

            var batch = new QuarantineBatch(folder, description, createdAt, moved);
            quarantine.SaveManifest(batch);
            return new JunkCleanupResult(moved.Count, moved.Sum(m => m.Length), skipped, batch);
        }
        finally
        {
            if (journal is not null)
            {
                journal.Dispose();
                quarantine.FinishJournal(folder, nothingMoved: moved.Count == 0);
            }
        }

        void MoveAll()
        {
            for (var c = 0; c < categories.Count; c++)
            {
                var category = categories[c];
                progress?.Report($"Cleaning {category.Name}…");
                for (var p = 0; p < category.Paths.Count; p++)
                {
                    var root = category.Paths[p];
                    if (!IsSafeRoot(root) || !fileSystem.DirectoryExists(root))
                    {
                        continue;
                    }

                    foreach (var file in fileSystem.EnumerateFiles(root, PatternFor(category), recursive: true).ToList())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (file.LastWriteTimeUtc > cutoff || !IsUnder(file.Path, root))
                        {
                            continue;
                        }

                        var relative = Path.GetRelativePath(root, file.Path);
                        var destination = Path.Combine(folder, $"{c:D2}-{category.Id}", p.ToString(), relative);
                        var entry = new QuarantinedFile(file.Path, destination, file.Length);
                        journal ??= new QuarantineJournal(folder, description, createdAt);
                        journal.Record(entry);
                        try
                        {
                            files.Move(file.Path, destination);
                            moved.Add(entry);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            skipped++; // in use or protected
                        }
                    }
                }
            }
        }
    }

    private static string PatternFor(JunkCategory category) => category.Id == "thumbnail-cache" ? "thumbcache_*.db" : "*";

    /// <summary>Never clean a drive root or a bare top-level folder, whatever a category says.</summary>
    internal static bool IsSafeRoot(string root)
    {
        var full = Path.GetFullPath(root).TrimEnd('\\', '/');
        var depth = full.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).Length;
        return depth >= 3;
    }

    private static bool IsUnder(string path, string root)
    {
        var relative = Path.GetRelativePath(root, path);
        return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }
}
