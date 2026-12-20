using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

/// <summary>Reads the real registry (64-bit view). Opens every key read-only.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryReader : IRegistryReader
{
    public bool KeyExists(Hive hive, string path) => With(hive, path, _ => true, false);

    public IReadOnlyList<string> GetSubKeyNames(Hive hive, string path) => With(hive, path, k => (IReadOnlyList<string>)k.GetSubKeyNames(), []);

    public IReadOnlyList<string> GetValueNames(Hive hive, string path) => With(hive, path, k => (IReadOnlyList<string>)k.GetValueNames(), []);

    public object? GetValue(Hive hive, string path, string name) =>
        With(hive, path, k => k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames), null);

    private static T With<T>(Hive hive, string path, Func<RegistryKey, T> read, T fallback)
    {
        try
        {
            using var root = RegistryKey.OpenBaseKey(
                hive == Hive.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine,
                RegistryView.Registry64);
            using var key = root.OpenSubKey(path, writable: false);
            return key is null ? fallback : read(key);
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return fallback;
        }
    }
}
