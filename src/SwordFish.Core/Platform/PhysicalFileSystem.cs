using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

public sealed class PhysicalFileSystem : IFileSystem
{
    private static EnumerationOptions Options(bool recursive) => new()
    {
        RecurseSubdirectories = recursive,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        ReturnSpecialDirectories = false,
    };

    public bool FileExists(string path) => File.Exists(path);

    public bool DirectoryExists(string path) => Directory.Exists(path);

    public IEnumerable<FileEntry> EnumerateFiles(string directory, string searchPattern = "*", bool recursive = true)
    {
        IEnumerable<FileInfo> files;
        try
        {
            files = new DirectoryInfo(directory).EnumerateFiles(searchPattern, Options(recursive));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using var enumerator = files.GetEnumerator();
        while (true)
        {
            FileEntry entry;
            try
            {
                if (!enumerator.MoveNext())
                {
                    yield break;
                }

                var file = enumerator.Current;
                entry = new FileEntry(file.FullName, file.Length, file.LastWriteTimeUtc);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                yield break;
            }

            yield return entry;
        }
    }

    public IEnumerable<string> EnumerateFileNames(string directory, string searchPattern = "*")
    {
        try
        {
            return Directory.EnumerateFiles(directory, searchPattern, Options(recursive: false)).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public string ExpandEnvironmentVariables(string value) => Environment.ExpandEnvironmentVariables(value);
}
