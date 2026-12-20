using System.Runtime.Versioning;
using Microsoft.Win32;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryWriter : IRegistryWriter
{
    public void SetBinaryValue(Hive hive, string path, string name, byte[] value)
    {
        using var root = Open(hive);
        using var key = root.CreateSubKey(path, writable: true);
        key.SetValue(name, value, RegistryValueKind.Binary);
    }

    public void DeleteValue(Hive hive, string path, string name)
    {
        using var root = Open(hive);
        using var key = root.OpenSubKey(path, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public void DeleteKeyTree(Hive hive, string path)
    {
        using var root = Open(hive);
        root.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
    }

    private static RegistryKey Open(Hive hive) => RegistryKey.OpenBaseKey(
        hive == Hive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine,
        RegistryView.Registry64);
}
