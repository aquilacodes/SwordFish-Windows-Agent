using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Models;

public enum FindingSeverity
{
    Info,
    Low,
    Medium,
}

public enum RegistryFindingKind
{
    BrokenStartupEntry,
    OrphanedUninstallEntry,
    BrokenAppPath,
    MissingSharedDll,
}

/// <summary>A registry entry that points at something that no longer exists. Reported only.</summary>
public sealed record RegistryFinding
{
    public required RegistryFindingKind Kind { get; init; }

    public required Hive Hive { get; init; }

    public required string KeyPath { get; init; }

    public string? ValueName { get; init; }

    public required string Title { get; init; }

    public required string Detail { get; init; }

    public string? MissingTarget { get; init; }

    public FindingSeverity Severity { get; init; } = FindingSeverity.Low;

    public string FullKeyPath => $@"{Hive.ToShortName()}\{KeyPath}";
}
