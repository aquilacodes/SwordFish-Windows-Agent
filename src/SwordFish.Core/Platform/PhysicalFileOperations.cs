using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

public sealed class PhysicalFileOperations : IFileOperations
{
    public void Move(string source, string destination)
    {
        var folder = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        File.Move(source, destination, overwrite: false);
    }

    public void DeleteDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
