namespace SwordFish.Core.Abstractions;

/// <summary>Deletes single files. Both methods throw IOException or UnauthorizedAccessException if the file was kept.</summary>
public interface IFileDeleter
{
    void MoveToRecycleBin(string path);

    void DeletePermanently(string path);
}
