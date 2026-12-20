namespace SwordFish.Core.Abstractions;

/// <summary>File changes used by the junk cleaner and the quarantine.</summary>
public interface IFileOperations
{
    /// <summary>Moves a file, creating the destination folder. Throws IOException if the file is in use.</summary>
    void Move(string source, string destination);

    void DeleteDirectory(string path);
}
