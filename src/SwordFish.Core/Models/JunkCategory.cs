namespace SwordFish.Core.Models;

/// <summary>Size of one kind of disposable data, as found by a scan. Nothing is deleted.</summary>
public sealed record JunkCategory
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required IReadOnlyList<string> Paths { get; init; }

    public int FileCount { get; init; }

    public long TotalBytes { get; init; }

    /// <summary>Files old enough that removing them is very unlikely to affect running programs.</summary>
    public int ReclaimableFileCount { get; init; }

    public long ReclaimableBytes { get; init; }

    public bool RequiresAdmin { get; init; }
}
