namespace SwordFish.Core.Abstractions;

public readonly record struct FileEntry(string Path, long Length, DateTime LastWriteTimeUtc);

/// <summary>Read-only file system access used by the scanners.</summary>
public interface IFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    /// <summary>
    /// Enumerates files under <paramref name="directory"/>, silently skipping anything that
    /// cannot be read (access denied, files in use, reparse points).
    /// </summary>
    IEnumerable<FileEntry> EnumerateFiles(string directory, string searchPattern = "*", bool recursive = true);

    IEnumerable<string> EnumerateFileNames(string directory, string searchPattern = "*");

    string ExpandEnvironmentVariables(string value);
}
