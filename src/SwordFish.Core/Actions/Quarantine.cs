using System.Text.Json;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Actions;

public sealed record QuarantinedFile(string OriginalPath, string QuarantinePath, long Length);

public sealed record QuarantineBatch(string Folder, string Description, DateTimeOffset CreatedAt, IReadOnlyList<QuarantinedFile> Files)
{
    public long TotalBytes => Files.Sum(f => f.Length);
}

/// <summary>
/// Junk files are moved here instead of being deleted, so a clean-up can be undone.
/// Batches older than <see cref="RetentionPeriod"/> are deleted for good.
/// </summary>
public sealed class Quarantine(string root, IFileOperations files, TimeProvider? clock = null)
{
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(3);

    private const string ManifestName = "quarantine.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public string Root => root;

    public string NewBatchFolder() => Path.Combine(root, _clock.GetLocalNow().ToString("yyyyMMdd-HHmmss-fff"));

    public void SaveManifest(QuarantineBatch batch)
    {
        Directory.CreateDirectory(batch.Folder);
        var manifest = Path.Combine(batch.Folder, ManifestName);
        File.WriteAllText(manifest + ".tmp", JsonSerializer.Serialize(batch, JsonOptions));
        File.Move(manifest + ".tmp", manifest, overwrite: true);
    }

    /// <summary>Tidies up after a clean-up. The journal stays if files were moved but the manifest is missing.</summary>
    internal void FinishJournal(string folder, bool nothingMoved)
    {
        try
        {
            if (nothingMoved)
            {
                files.DeleteDirectory(folder);
            }
            else if (File.Exists(Path.Combine(folder, ManifestName)))
            {
                File.Delete(Path.Combine(folder, QuarantineJournal.FileName));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Harmless leftovers; the manifest wins when both exist.
        }
    }

    public IReadOnlyList<QuarantineBatch> List()
    {
        if (!Directory.Exists(root))
        {
            return [];
        }

        var batches = new List<QuarantineBatch>();
        foreach (var folder in Directory.EnumerateDirectories(root))
        {
            var manifest = Path.Combine(folder, ManifestName);
            if (!File.Exists(manifest))
            {
                if (QuarantineJournal.Recover(folder) is { } recovered)
                {
                    batches.Add(recovered);
                }

                continue;
            }

            try
            {
                var batch = JsonSerializer.Deserialize<QuarantineBatch>(File.ReadAllText(manifest));
                if (batch is not null)
                {
                    batches.Add(batch with { Folder = folder });
                }
            }
            catch (JsonException)
            {
                // A damaged manifest is left alone rather than guessed at.
            }
        }

        return batches.OrderByDescending(b => b.CreatedAt).ToList();
    }

    /// <summary>Moves every file in the batch back where it came from. Files that now exist there are kept.</summary>
    public (int Restored, int Skipped) Restore(QuarantineBatch batch)
    {
        int restored = 0, skipped = 0;
        foreach (var file in batch.Files)
        {
            try
            {
                if (File.Exists(file.QuarantinePath) && !File.Exists(file.OriginalPath))
                {
                    files.Move(file.QuarantinePath, file.OriginalPath);
                    restored++;
                }
                else
                {
                    skipped++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped++;
            }
        }

        if (skipped == 0)
        {
            files.DeleteDirectory(batch.Folder);
        }

        return (restored, skipped);
    }

    public void Delete(QuarantineBatch batch) => files.DeleteDirectory(batch.Folder);

    /// <summary>Deletes batches past the retention period. Returns the bytes freed.</summary>
    public long PurgeExpired()
    {
        var cutoff = _clock.GetUtcNow() - RetentionPeriod;
        long freed = 0;
        foreach (var batch in List().Where(b => b.CreatedAt <= cutoff))
        {
            freed += batch.TotalBytes;
            Delete(batch);
        }

        return freed;
    }
}
