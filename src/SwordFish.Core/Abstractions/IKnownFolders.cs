namespace SwordFish.Core.Abstractions;

/// <summary>Well-known folder locations, so scanners can be tested without a real Windows profile.</summary>
public interface IKnownFolders
{
    string? UserStartup { get; }

    string? CommonStartup { get; }

    string? UserTemp { get; }

    string? WindowsDirectory { get; }

    string? LocalAppData { get; }

    string? ProgramData { get; }
}
