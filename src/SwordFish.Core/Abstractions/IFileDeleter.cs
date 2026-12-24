namespace SwordFish.Core.Abstractions;

/// <summary>Deletes single files. Both methods throw IOException or UnauthorizedAccessException if the file was kept.</summary>
public interface IFileDeleter
{
    /// <summary>True if the file is in the Recycle Bin, false if the person agreed when Windows offered to delete it for good.</summary>
    bool MoveToRecycleBin(string path);

    void DeletePermanently(string path);
}
