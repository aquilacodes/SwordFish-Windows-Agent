using System.Text.Json;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Actions;

public sealed record BackupEntry(string Folder, string Description, DateTimeOffset CreatedAt, bool Applied, bool Undone, IReadOnlyList<string> RegFiles);

/// <summary>Lists the backups made by <see cref="SafeChangeExecutor"/> and undoes a change from them.</summary>
public sealed class BackupHistory(string root, IRegistryBackupService backup)
{
    private const string UndoneMarker = "undone.txt";

    public IReadOnlyList<BackupEntry> List()
    {
        if (!Directory.Exists(root))
        {
            return [];
        }

        var entries = new List<BackupEntry>();
        foreach (var folder in Directory.EnumerateDirectories(root))
        {
            var manifest = Path.Combine(folder, "manifest.json");
            if (!File.Exists(manifest))
            {
                continue;
            }

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
                var rootElement = doc.RootElement;
                entries.Add(new BackupEntry(
                    folder,
                    rootElement.GetProperty("Description").GetString() ?? "",
                    rootElement.GetProperty("CreatedAt").GetDateTimeOffset(),
                    rootElement.GetProperty("Applied").GetBoolean(),
                    File.Exists(Path.Combine(folder, UndoneMarker)),
                    Directory.GetFiles(folder, "*.reg").Order(StringComparer.Ordinal).ToList()));
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                // Skip damaged manifests.
            }
        }

        return entries.OrderByDescending(e => e.CreatedAt).ToList();
    }

    /// <summary>Imports every .reg file of the backup, putting those keys back as they were.</summary>
    public async Task<SafetyStepResult> UndoAsync(BackupEntry entry, CancellationToken cancellationToken = default)
    {
        if (entry.RegFiles.Count == 0)
        {
            return SafetyStepResult.Fail("This backup has no registry files.");
        }

        foreach (var file in entry.RegFiles)
        {
            var result = await backup.ImportAsync(file, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                return result;
            }
        }

        await File.WriteAllTextAsync(Path.Combine(entry.Folder, UndoneMarker), DateTimeOffset.Now.ToString("O"), cancellationToken).ConfigureAwait(false);
        return SafetyStepResult.Ok($"Undid \"{entry.Description}\".");
    }
}
