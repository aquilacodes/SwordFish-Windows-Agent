namespace SwordFish.Core.Abstractions;

/// <summary>Read-only access to a person's own files, used to find large and duplicate files.</summary>
public interface IFileInventory
{
    /// <summary>
    /// Lists the files under <paramref name="root"/> that take up space on this PC. Links, system files and
    /// online-only cloud files are left out, unreadable folders are skipped, and folders for which
    /// <paramref name="skipDirectory"/> returns true are never opened.
    /// </summary>
    IEnumerable<FileEntry> EnumerateFiles(string root, Func<string, bool> skipDirectory);

    /// <summary>The file as it is right now, or null if it is gone or unreadable.</summary>
    FileEntry? Get(string path);

    /// <summary>
    /// Hash of the first <paramref name="maxBytes"/> bytes, or of the whole file when null.
    /// Returns null if the file can't be read.
    /// </summary>
    string? Hash(string path, long? maxBytes, CancellationToken cancellationToken);

    /// <summary>Identifies the data on disk, so two names (hard links) for one file can be told apart from two copies. Null if unknown.</summary>
    string? GetIdentity(string path);
}
