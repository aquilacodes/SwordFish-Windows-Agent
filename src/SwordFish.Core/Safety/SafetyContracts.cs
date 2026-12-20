using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Safety;

public sealed record SafetyStepResult(bool Succeeded, string Message, string? ArtifactPath = null)
{
    public static SafetyStepResult Ok(string message, string? artifact = null) => new(true, message, artifact);

    public static SafetyStepResult Fail(string message) => new(false, message);
}

/// <summary>Creates a Windows System Restore point.</summary>
public interface IRestorePointService
{
    Task<SafetyStepResult> CreateAsync(string description, CancellationToken cancellationToken = default);
}

/// <summary>Exports a registry key (and its subkeys) to a .reg file that can be double-clicked to restore.</summary>
public interface IRegistryBackupService
{
    Task<SafetyStepResult> ExportAsync(Hive hive, string keyPath, string destinationFile, CancellationToken cancellationToken = default);
}

/// <summary>What a change is about to touch, so it can be backed up first.</summary>
public sealed record ChangePlan
{
    public required string Description { get; init; }

    /// <summary>Every registry key the change may modify or delete.</summary>
    public IReadOnlyList<(Hive Hive, string KeyPath)> RegistryKeys { get; init; } = [];

    /// <summary>
    /// When true (the default), the change is refused unless a restore point was created.
    /// Windows allows one restore point per 24 hours by default; see <see cref="ChangeOutcome"/>.
    /// </summary>
    public bool RequireRestorePoint { get; init; } = true;
}

public sealed record ChangeOutcome(bool Applied, string BackupFolder, IReadOnlyList<SafetyStepResult> Steps, string? Error = null);
