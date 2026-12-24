using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Tests.Fakes;

/// <summary>In-memory files with content, plus a deleter that records what it was asked to do.</summary>
public sealed class FakeInventory : IFileInventory, IFileDeleter
{
    private static readonly DateTime Old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly Dictionary<string, (FileEntry Entry, string Content)> _files = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Identities { get; } = [];

    public HashSet<string> Unreadable { get; } = [];

    public HashSet<string> Undeletable { get; } = [];

    public List<string> FullyRead { get; } = [];

    public List<string> Recycled { get; } = [];

    public List<string> Deleted { get; } = [];

    public FakeInventory Add(string path, long length, string content = "", DateTime? modified = null)
    {
        _files[path] = (new FileEntry(path, length, modified ?? Old), content);
        return this;
    }

    public IEnumerable<FileEntry> EnumerateFiles(string root, Func<string, bool> skipDirectory)
    {
        var prefix = root.TrimEnd('\\') + "\\";
        foreach (var (path, file) in _files.Where(f => f.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            var skipped = false;
            for (var slash = path.IndexOf('\\', prefix.Length); slash > 0 && !skipped; slash = path.IndexOf('\\', slash + 1))
            {
                skipped = skipDirectory(path[..slash]);
            }

            if (!skipped)
            {
                yield return file.Entry;
            }
        }
    }

    public FileEntry? Get(string path) => _files.TryGetValue(path, out var file) ? file.Entry : null;

    /// <summary>"start|rest": the opening bytes are the part before the bar.</summary>
    public string? Hash(string path, long? maxBytes, CancellationToken cancellationToken)
    {
        if (Unreadable.Contains(path))
        {
            return null;
        }

        if (maxBytes is null)
        {
            FullyRead.Add(path);
        }

        var content = _files[path].Content;
        return maxBytes is null ? content : content.Split('|')[0];
    }

    public string? GetIdentity(string path) => Identities.GetValueOrDefault(path);

    /// <summary>Files Windows deletes for good, after asking, because they don't fit in the bin.</summary>
    public HashSet<string> TooBigForBin { get; } = [];

    public bool MoveToRecycleBin(string path)
    {
        Remove(path, Recycled);
        return !TooBigForBin.Contains(path);
    }

    public void DeletePermanently(string path) => Remove(path, Deleted);

    private void Remove(string path, List<string> log)
    {
        if (Undeletable.Contains(path))
        {
            throw new IOException("in use");
        }

        _files.Remove(path);
        log.Add(path);
    }
}
