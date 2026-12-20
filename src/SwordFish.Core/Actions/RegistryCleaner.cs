using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;

namespace SwordFish.Core.Actions;

public sealed record RegistryCleanupResult(ChangeOutcome Outcome, int Removed, IReadOnlyList<string> Failures);

/// <summary>
/// Removes registry leftovers found by <see cref="RegistryScanner"/>. Requires a restore point
/// and a .reg backup of every affected key, and refuses to touch any key outside the few
/// locations the scanner looks at.
/// </summary>
public sealed class RegistryCleaner(IRegistryWriter writer, SafeChangeExecutor executor)
{
    private static readonly string[] AllowedRoots =
    [
        StartupScanner.RunKey,
        StartupScanner.RunOnceKey,
        StartupScanner.Run32Key,
        StartupScanner.RunOnce32Key,
        RegistryScanner.UninstallKey,
        RegistryScanner.Uninstall32Key,
        RegistryScanner.AppPathsKey,
        RegistryScanner.SharedDllsKey,
    ];

    public async Task<RegistryCleanupResult> RemoveAsync(IReadOnlyList<RegistryFinding> findings, CancellationToken cancellationToken = default)
    {
        if (findings.Count == 0)
        {
            throw new ArgumentException("Nothing selected.", nameof(findings));
        }

        foreach (var finding in findings)
        {
            EnsureAllowed(finding);
        }

        var keys = findings
            .Select(f => (f.Hive, f.KeyPath))
            .Distinct()
            .ToList();

        var plan = new ChangePlan
        {
            Description = findings.Count == 1 ? $"Remove {findings[0].Title}" : $"Remove {findings.Count} registry leftovers",
            RegistryKeys = keys,
            RequireRestorePoint = true,
        };

        var removed = 0;
        var failures = new List<string>();
        var outcome = await executor.ExecuteAsync(plan, _ =>
        {
            foreach (var finding in findings)
            {
                try
                {
                    Remove(finding);
                    removed++;
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
                {
                    failures.Add($"{finding.Title}: {ex.Message}");
                }
            }

            return Task.CompletedTask;
        }, cancellationToken).ConfigureAwait(false);

        return new RegistryCleanupResult(outcome, removed, failures);
    }

    private void Remove(RegistryFinding finding)
    {
        switch (finding.Kind)
        {
            case RegistryFindingKind.BrokenStartupEntry:
            case RegistryFindingKind.MissingSharedDll:
                writer.DeleteValue(finding.Hive, finding.KeyPath, finding.ValueName!);
                break;
            case RegistryFindingKind.OrphanedUninstallEntry:
            case RegistryFindingKind.BrokenAppPath:
                writer.DeleteKeyTree(finding.Hive, finding.KeyPath);
                break;
            default:
                throw new InvalidOperationException($"Unknown finding kind {finding.Kind}.");
        }
    }

    /// <summary>Guards against ever deleting a key the scanner did not produce.</summary>
    internal static void EnsureAllowed(RegistryFinding finding)
    {
        var path = finding.KeyPath.TrimEnd('\\');
        var deletesKey = finding.Kind is RegistryFindingKind.OrphanedUninstallEntry or RegistryFindingKind.BrokenAppPath;
        var allowed = AllowedRoots.Any(root => deletesKey
            ? path.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase) && !path[(root.Length + 1)..].Contains('\\')
            : path.Equals(root, StringComparison.OrdinalIgnoreCase));

        if (!allowed || (!deletesKey && finding.ValueName is null))
        {
            throw new InvalidOperationException($@"Refusing to change {finding.FullKeyPath}: it is not a location SwordFish cleans.");
        }
    }
}
