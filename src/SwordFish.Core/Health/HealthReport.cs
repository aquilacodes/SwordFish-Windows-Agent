using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Health;

public enum HealthImpact
{
    Good,
    Minor,
    Major,
}

/// <summary>One reason the score went up or down, with what to do about it.</summary>
public sealed record HealthFactor(string Area, string Summary, int Penalty, HealthImpact Impact, string? Advice = null);

public sealed record HealthInputs
{
    public required IReadOnlyList<DriveSnapshot> Drives { get; init; }

    public required MemorySnapshot Memory { get; init; }

    public required TimeSpan Uptime { get; init; }

    public int EnabledStartupItems { get; init; }

    public int BrokenStartupItems { get; init; }

    public long ReclaimableJunkBytes { get; init; }

    public int RegistryFindings { get; init; }

    public IReadOnlyList<string> PendingRebootReasons { get; init; } = [];
}

public sealed record HealthReport(int Score, string Grade, IReadOnlyList<HealthFactor> Factors);
