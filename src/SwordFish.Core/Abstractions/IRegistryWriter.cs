namespace SwordFish.Core.Abstractions;

/// <summary>
/// Changes the registry. Only the action classes in <c>SwordFish.Core.Actions</c> receive this,
/// and they only call it from inside <see cref="Safety.SafeChangeExecutor"/>, after a backup.
/// </summary>
public interface IRegistryWriter
{
    void SetBinaryValue(Hive hive, string path, string name, byte[] value);

    /// <summary>Deletes one value. Does nothing if it is already gone.</summary>
    void DeleteValue(Hive hive, string path, string name);

    /// <summary>Deletes a key and everything under it. Does nothing if it is already gone.</summary>
    void DeleteKeyTree(Hive hive, string path);
}
