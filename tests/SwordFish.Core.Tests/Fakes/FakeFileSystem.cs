using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Tests.Fakes;

/// <summary>In-memory Windows-style file system (backslash paths, case-insensitive).</summary>
public sealed class FakeFileSystem : IFileSystem
{
    private readonly Dictionary<string, FileEntry> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Environment { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ProgramFiles"] = @"C:\Program Files",
        ["SystemRoot"] = @"C:\Windows",
        ["LOCALAPPDATA"] = @"C:\Users\me\AppData\Local",
    };

    public FakeFileSystem AddFile(string path, long length = 0, DateTime? lastWriteUtc = null)
    {
        _files[path] = new FileEntry(path, length, lastWriteUtc ?? new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        AddDirectory(path[..path.LastIndexOf('\\')]);
        return this;
    }

    public FakeFileSystem AddDirectory(string path)
    {
        var parts = path.TrimEnd('\\').Split('\\');
        for (var i = 1; i <= parts.Length; i++)
        {
            _directories.Add(string.Join('\\', parts[..i]));
        }

        return this;
    }

    public bool FileExists(string path) => _files.ContainsKey(path);

    public bool DirectoryExists(string path) => _directories.Contains(path.TrimEnd('\\'));

    public IEnumerable<FileEntry> EnumerateFiles(string directory, string searchPattern = "*", bool recursive = true)
    {
        var prefix = directory.TrimEnd('\\') + "\\";
        return _files.Values.Where(f =>
            f.Path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && (recursive || !f.Path[prefix.Length..].Contains('\\'))
            && Matches(f.Path[(f.Path.LastIndexOf('\\') + 1)..], searchPattern));
    }

    public IEnumerable<string> EnumerateFileNames(string directory, string searchPattern = "*") =>
        EnumerateFiles(directory, searchPattern, recursive: false).Select(f => f.Path);

    public string ExpandEnvironmentVariables(string value)
    {
        foreach (var (name, replacement) in Environment)
        {
            value = value.Replace($"%{name}%", replacement, StringComparison.OrdinalIgnoreCase);
        }

        return value;
    }

    private static bool Matches(string name, string pattern)
    {
        if (pattern == "*")
        {
            return true;
        }

        var star = pattern.IndexOf('*');
        return star < 0
            ? name.Equals(pattern, StringComparison.OrdinalIgnoreCase)
            : name.StartsWith(pattern[..star], StringComparison.OrdinalIgnoreCase)
              && name.EndsWith(pattern[(star + 1)..], StringComparison.OrdinalIgnoreCase);
    }
}
