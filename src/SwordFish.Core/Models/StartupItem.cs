namespace SwordFish.Core.Models;

public enum StartupScope
{
    CurrentUser,
    AllUsers,
}

public enum StartupSource
{
    RegistryRun,
    RegistryRunOnce,
    StartupFolder,
}

/// <summary>One program that Windows launches at sign-in.</summary>
public sealed record StartupItem
{
    public required string Name { get; init; }

    public required string Command { get; init; }

    /// <summary>The registry value name, or the file name (with extension) for Startup folder items.</summary>
    public required string EntryName { get; init; }

    public required StartupSource Source { get; init; }

    public required StartupScope Scope { get; init; }

    /// <summary>Human-readable location, e.g. <c>HKCU\Software\...\Run</c> or a folder path.</summary>
    public required string Location { get; init; }

    public bool Is32Bit { get; init; }

    /// <summary>False when the user disabled it in Task Manager / Settings > Apps > Startup.</summary>
    public bool IsEnabled { get; init; } = true;

    public string? TargetPath { get; init; }

    /// <summary>Null when the target cannot be judged (e.g. a bare program name resolved via PATH).</summary>
    public bool? TargetExists { get; init; }

    public bool IsBroken => TargetExists == false;

    /// <summary>RunOnce entries run a single time and can't be switched off like the others.</summary>
    public bool CanToggle => Source != StartupSource.RegistryRunOnce;
}
