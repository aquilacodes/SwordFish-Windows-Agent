using System.Text.Json;

namespace SwordFish.Core.Actions;

/// <summary>
/// Records each file just before it is moved into the quarantine, so a clean-up that was cut
/// short (SwordFish closed or crashed) can still be put back. A finished clean-up
/// replaces it with the batch manifest. The file is locked while the clean-up runs, so a batch
/// that is still being filled can't be restored or deleted.
/// </summary>
internal sealed class QuarantineJournal : IDisposable
{
    internal const string FileName = "journal.jsonl";

    private readonly StreamWriter _writer;

    private sealed record Header(string Description, DateTimeOffset CreatedAt);

    public QuarantineJournal(string folder, string description, DateTimeOffset createdAt)
    {
        Directory.CreateDirectory(folder);
        _writer = new StreamWriter(new FileStream(Path.Combine(folder, FileName), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            AutoFlush = true,
        };
        _writer.WriteLine(JsonSerializer.Serialize(new Header(description, createdAt)));
    }

    public void Record(QuarantinedFile file) => _writer.WriteLine(JsonSerializer.Serialize(file));

    public void Dispose() => _writer.Dispose();

    /// <summary>Rebuilds the batch from the files that really reached the quarantine. Null if there is nothing to put back, or the clean-up is still running.</summary>
    public static QuarantineBatch? Recover(string folder)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(Path.Combine(folder, FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // still being written, or gone
        }

        if (lines.Length == 0 || Parse<Header>(lines[0]) is not { } header)
        {
            return null;
        }

        var files = lines.Skip(1).Select(Parse<QuarantinedFile>).OfType<QuarantinedFile>().Where(f => File.Exists(f.QuarantinePath)).ToList();
        return files.Count == 0 ? null : new QuarantineBatch(folder, header.Description, header.CreatedAt, files);
    }

    private static T? Parse<T>(string line)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(line);
        }
        catch (JsonException)
        {
            return null; // the last line can be cut off
        }
    }
}
