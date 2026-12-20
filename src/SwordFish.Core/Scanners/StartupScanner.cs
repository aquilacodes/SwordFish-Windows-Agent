using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;

namespace SwordFish.Core.Scanners;

/// <summary>Lists everything that starts with Windows. Read-only.</summary>
public sealed class StartupScanner(IRegistryReader registry, IFileSystem fileSystem, IKnownFolders folders)
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    internal const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
    internal const string Run32Key = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    internal const string RunOnce32Key = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce";
    internal const string ApprovedRoot = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    public IReadOnlyList<StartupItem> Scan()
    {
        var items = new List<StartupItem>();

        foreach (var hive in new[] { Hive.CurrentUser, Hive.LocalMachine })
        {
            var scope = hive == Hive.CurrentUser ? StartupScope.CurrentUser : StartupScope.AllUsers;
            items.AddRange(ReadRunKey(hive, RunKey, StartupSource.RegistryRun, scope, is32: false, approvedSubKey: "Run"));
            items.AddRange(ReadRunKey(hive, RunOnceKey, StartupSource.RegistryRunOnce, scope, is32: false, approvedSubKey: null));
            if (hive == Hive.LocalMachine)
            {
                items.AddRange(ReadRunKey(hive, Run32Key, StartupSource.RegistryRun, scope, is32: true, approvedSubKey: "Run32"));
                items.AddRange(ReadRunKey(hive, RunOnce32Key, StartupSource.RegistryRunOnce, scope, is32: true, approvedSubKey: null));
            }
        }

        items.AddRange(ReadStartupFolder(folders.UserStartup, Hive.CurrentUser, StartupScope.CurrentUser));
        items.AddRange(ReadStartupFolder(folders.CommonStartup, Hive.LocalMachine, StartupScope.AllUsers));

        return items
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private IEnumerable<StartupItem> ReadRunKey(Hive hive, string path, StartupSource source, StartupScope scope, bool is32, string? approvedSubKey)
    {
        foreach (var name in registry.GetValueNames(hive, path))
        {
            if (registry.GetValue(hive, path, name) is not string command || string.IsNullOrWhiteSpace(command))
            {
                continue;
            }

            var target = CommandLine.ExtractExecutable(command, fileSystem);
            yield return new StartupItem
            {
                Name = string.IsNullOrEmpty(name) ? "(Default)" : name,
                Command = command,
                EntryName = name,
                Source = source,
                Scope = scope,
                Location = $@"{hive.ToShortName()}\{path}",
                Is32Bit = is32,
                IsEnabled = approvedSubKey is null || IsApproved(hive, approvedSubKey, name),
                TargetPath = target,
                TargetExists = CommandLine.IsCheckablePath(target) ? fileSystem.FileExists(target!) : null,
            };
        }
    }

    private IEnumerable<StartupItem> ReadStartupFolder(string? folder, Hive approvedHive, StartupScope scope)
    {
        if (string.IsNullOrEmpty(folder) || !fileSystem.DirectoryExists(folder))
        {
            yield break;
        }

        foreach (var file in fileSystem.EnumerateFileNames(folder))
        {
            var fileName = file[(file.LastIndexOfAny(['\\', '/']) + 1)..];
            if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            yield return new StartupItem
            {
                Name = Path.GetFileNameWithoutExtension(fileName),
                Command = file,
                EntryName = fileName,
                Source = StartupSource.StartupFolder,
                Scope = scope,
                Location = folder,
                IsEnabled = IsApproved(approvedHive, "StartupFolder", fileName),
                TargetPath = file,
                TargetExists = true,
            };
        }
    }

    /// <summary>
    /// Windows records Task Manager's enable/disable choice in StartupApproved as a 12-byte
    /// binary value. An even first byte (0x02, 0x06) means enabled, an odd one (0x03, 0x07) disabled.
    /// No value means enabled.
    /// </summary>
    internal bool IsApproved(Hive hive, string approvedSubKey, string valueName)
    {
        var value = registry.GetValue(hive, $@"{ApprovedRoot}\{approvedSubKey}", valueName);
        return value is not byte[] { Length: > 0 } bytes || (bytes[0] & 1) == 0;
    }
}
