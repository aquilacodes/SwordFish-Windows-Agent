using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Safety;

/// <summary>
/// Decides which files the large and duplicate file pages may list and delete. Windows, installed programs
/// and SwordFish's own backups are off limits: they should be removed by uninstalling or from the Safety page.
/// Works on Windows paths as text, so it behaves the same wherever the tests run.
/// </summary>
public sealed class FileGuard(IKnownFolders folders, params string[] ownFolders)
{
    /// <summary>Folders (and files) at the top of any drive that belong to Windows or to installed programs.</summary>
    private static readonly HashSet<string> ProtectedTopLevel = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "Windows.old", "Program Files", "Program Files (x86)", "ProgramData",
        "$Recycle.Bin", "System Volume Information", "Recovery", "Boot", "EFI", "Config.Msi", "MSOCache",
        "$WINDOWS.~BT", "$Windows.~WS", "$WinREAgent", "$SysReset",
        "pagefile.sys", "swapfile.sys", "hiberfil.sys", "bootmgr", "BOOTNXT", "DumpStack.log", "DumpStack.log.tmp",
    };

    private readonly string[] _protectedFolders =
        new[] { folders.WindowsDirectory, folders.ProgramData }.Concat(ownFolders)
            .Where(f => !string.IsNullOrEmpty(f)).Select(f => Normalize(f!)).ToArray();

    /// <summary>True for files and folders that must never be listed or deleted.</summary>
    public bool IsProtected(string path)
    {
        var full = Normalize(path);
        var parts = full.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Contains(".."))
        {
            return true;
        }

        if (parts.Length > 1 && parts[0].EndsWith(':') && ProtectedTopLevel.Contains(parts[1]))
        {
            return true;
        }

        // Every user's registry is stored in these files.
        if (parts[^1].StartsWith("ntuser.", StringComparison.OrdinalIgnoreCase)
            || parts[^1].StartsWith("usrclass.dat", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return _protectedFolders.Any(f => IsSameOrUnder(full, f));
    }

    /// <summary>
    /// Folders apps manage themselves (AppData, node_modules, .git and the like). Identical files there are
    /// there on purpose, so the duplicate finder doesn't look inside.
    /// </summary>
    public static bool IsAppManagedFolder(string directory)
    {
        var name = Normalize(directory).Split('\\')[^1];
        return name.StartsWith('.')
               || name.Equals("AppData", StringComparison.OrdinalIgnoreCase)
               || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAppData(string path) =>
        Normalize(path).Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase);

    public static bool IsSameOrUnder(string path, string folder)
    {
        path = Normalize(path);
        folder = Normalize(folder);
        return path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
               && (path.Length == folder.Length || path[folder.Length] == '\\');
    }

    private static string Normalize(string path)
    {
        path = path.Replace('/', '\\');
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        return path.TrimEnd('\\');
    }
}
