using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Scanners;

/// <summary>Extracts the program path from command lines stored in the registry.</summary>
public static class CommandLine
{
    private static readonly string[] ExecutableExtensions = [".exe", ".com", ".bat", ".cmd", ".scr", ".lnk"];

    /// <summary>
    /// Returns the executable a command line launches, with environment variables expanded.
    /// Handles quoted paths, unquoted paths containing spaces, and trailing arguments.
    /// Returns null when the command is empty.
    /// </summary>
    public static string? ExtractExecutable(string? commandLine, IFileSystem fileSystem)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        var expanded = fileSystem.ExpandEnvironmentVariables(commandLine.Trim());

        if (expanded.StartsWith('"'))
        {
            var close = expanded.IndexOf('"', 1);
            return close > 1 ? expanded[1..close] : expanded.Trim('"');
        }

        // Unquoted: "C:\Program Files\App\app.exe -min" is ambiguous, so take the shortest
        // prefix that ends in a known executable extension and is followed by a space or the end.
        var lower = expanded.ToLowerInvariant();
        var best = -1;
        foreach (var ext in ExecutableExtensions)
        {
            var searchFrom = 0;
            while (true)
            {
                var index = lower.IndexOf(ext, searchFrom, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                var end = index + ext.Length;
                if (end == lower.Length || lower[end] == ' ' || lower[end] == ',')
                {
                    if (best < 0 || end < best)
                    {
                        best = end;
                    }

                    break;
                }

                searchFrom = index + 1;
            }
        }

        if (best > 0)
        {
            return expanded[..best];
        }

        var space = expanded.IndexOf(' ');
        return space > 0 ? expanded[..space] : expanded;
    }

    /// <summary>
    /// True when the path is rooted (e.g. <c>C:\...</c>), so its existence can be checked.
    /// Bare names such as <c>rundll32.exe</c> are resolved through PATH by Windows and are not judged.
    /// </summary>
    public static bool IsCheckablePath(string? path) =>
        !string.IsNullOrEmpty(path)
        && path.Length >= 3
        && ((char.IsAsciiLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/'))
            || path.StartsWith(@"\\", StringComparison.Ordinal));
}
