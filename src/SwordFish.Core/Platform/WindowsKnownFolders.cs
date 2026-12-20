using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

public sealed class WindowsKnownFolders : IKnownFolders
{
    public string? UserStartup => NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.Startup));

    public string? CommonStartup => NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));

    public string? UserTemp => NullIfEmpty(Path.GetTempPath().TrimEnd('\\', '/'));

    public string? WindowsDirectory => NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.Windows));

    public string? LocalAppData => NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public string? ProgramData => NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

    private static string? NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;
}
