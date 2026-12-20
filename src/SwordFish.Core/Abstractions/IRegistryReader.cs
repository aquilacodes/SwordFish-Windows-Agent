namespace SwordFish.Core.Abstractions;

/// <summary>The two registry hives SwordFish inspects.</summary>
public enum Hive
{
    CurrentUser,
    LocalMachine,
}

/// <summary>
/// Read-only access to the Windows registry. There are deliberately no write methods here:
/// scanners can never change the system. Paths are relative to the hive, e.g.
/// <c>Software\Microsoft\Windows\CurrentVersion\Run</c>, and are read from the 64-bit view
/// (use <c>Software\WOW6432Node\...</c> for 32-bit entries).
/// </summary>
public interface IRegistryReader
{
    bool KeyExists(Hive hive, string path);

    IReadOnlyList<string> GetSubKeyNames(Hive hive, string path);

    IReadOnlyList<string> GetValueNames(Hive hive, string path);

    /// <summary>Returns the value, or null when the key or value is missing. "" names the default value.</summary>
    object? GetValue(Hive hive, string path, string name);
}

public static class HiveNames
{
    public static string ToShortName(this Hive hive) => hive switch
    {
        Hive.CurrentUser => "HKCU",
        Hive.LocalMachine => "HKLM",
        _ => throw new ArgumentOutOfRangeException(nameof(hive)),
    };
}
