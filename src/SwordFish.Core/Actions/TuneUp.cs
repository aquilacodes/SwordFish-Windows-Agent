using SwordFish.Core.Models;

namespace SwordFish.Core.Actions;

/// <summary>What a tune-up did. A part that wasn't asked for is null; a part that failed has an error.</summary>
public sealed record TuneUpResult(JunkCleanupResult? Junk, string? JunkError, RegistryCleanupResult? Registry, string? RegistryError)
{
    public int RegistryRemoved => Registry?.Removed ?? 0;

    public bool HasErrors => JunkError is not null || RegistryError is not null || Registry?.Failures.Count > 0;

    public bool ChangedAnything => Junk?.MovedFiles > 0 || RegistryRemoved > 0;
}

/// <summary>
/// Runs the chosen fixes in one go, through the same cleaners as the individual pages, so every
/// backup and check applies. The registry goes first because it makes the restore point. One
/// part failing doesn't stop the other.
/// </summary>
public sealed class TuneUp(JunkCleaner junkCleaner, RegistryCleaner registryCleaner)
{
    public async Task<TuneUpResult> RunAsync(
        IReadOnlyList<JunkCategory> junk,
        IReadOnlyList<RegistryFinding> findings,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        RegistryCleanupResult? registryResult = null;
        string? registryError = null;
        if (findings.Count > 0)
        {
            progress?.Report("Creating a restore point and removing registry leftovers. This can take a minute…");
            try
            {
                registryResult = await registryCleaner.RemoveAsync(findings, cancellationToken).ConfigureAwait(false);
                registryError = registryResult.Outcome.Applied ? null : registryResult.Outcome.Error;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                registryError = ex.Message;
            }
        }

        JunkCleanupResult? junkResult = null;
        string? junkError = null;
        if (junk.Count > 0)
        {
            try
            {
                junkResult = await junkCleaner.CleanAsync(junk, progress, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                junkError = ex.Message;
            }
        }

        return new TuneUpResult(junkResult, junkError, registryResult, registryError);
    }
}
