using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;

namespace SwordFish.Core.Scanners;

/// <summary>
/// Finds registry entries that reference files or folders that are gone. It only reports:
/// it never deletes or edits anything. Checks are conservative so that a finding is
/// almost always a genuine leftover.
/// </summary>
public sealed class RegistryScanner(IRegistryReader registry, IFileSystem fileSystem, StartupScanner startupScanner)
{
    internal const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string Uninstall32Key = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string AppPathsKey = @"Software\Microsoft\Windows\CurrentVersion\App Paths";
    internal const string SharedDllsKey = @"Software\Microsoft\Windows\CurrentVersion\SharedDLLs";

    public IReadOnlyList<RegistryFinding> Scan(CancellationToken cancellationToken = default)
    {
        var findings = new List<RegistryFinding>();
        findings.AddRange(BrokenStartupEntries());
        cancellationToken.ThrowIfCancellationRequested();
        findings.AddRange(OrphanedUninstallEntries());
        cancellationToken.ThrowIfCancellationRequested();
        findings.AddRange(BrokenAppPaths());
        cancellationToken.ThrowIfCancellationRequested();
        findings.AddRange(MissingSharedDlls());
        return findings;
    }

    private IEnumerable<RegistryFinding> BrokenStartupEntries() =>
        startupScanner.Scan()
            .Where(i => i.IsBroken && i.Source != StartupSource.StartupFolder)
            .Select(i => new RegistryFinding
            {
                Kind = RegistryFindingKind.BrokenStartupEntry,
                Hive = i.Scope == StartupScope.CurrentUser ? Hive.CurrentUser : Hive.LocalMachine,
                KeyPath = i.Location[5..], // strip "HKCU\" / "HKLM\"
                ValueName = i.EntryName,
                Title = $"Startup entry \"{i.Name}\" points to a missing program",
                Detail = $"Windows tries to run {i.TargetPath} at sign-in, but the file is gone.",
                MissingTarget = i.TargetPath,
                Severity = FindingSeverity.Medium,
            });

    /// <summary>
    /// An uninstall entry is orphaned when both its install folder and its uninstaller are gone:
    /// it shows up in Settings > Apps but can never be removed from there.
    /// </summary>
    private IEnumerable<RegistryFinding> OrphanedUninstallEntries()
    {
        var roots = new[]
        {
            (Hive.LocalMachine, UninstallKey),
            (Hive.LocalMachine, Uninstall32Key),
            (Hive.CurrentUser, UninstallKey),
        };

        foreach (var (hive, root) in roots)
        {
            foreach (var sub in registry.GetSubKeyNames(hive, root))
            {
                var path = $@"{root}\{sub}";
                if (registry.GetValue(hive, path, "SystemComponent") is int and 1)
                {
                    continue;
                }

                var displayName = registry.GetValue(hive, path, "DisplayName") as string;
                if (string.IsNullOrWhiteSpace(displayName))
                {
                    continue; // hidden components and updates; not shown to users
                }

                var installLocation = (registry.GetValue(hive, path, "InstallLocation") as string)?.Trim().Trim('"');
                var uninstaller = CommandLine.ExtractExecutable(registry.GetValue(hive, path, "UninstallString") as string, fileSystem);

                // MSI uninstallers run through msiexec, which always exists; judge by folder only.
                var uninstallerCheckable = CommandLine.IsCheckablePath(uninstaller);
                var locationCheckable = CommandLine.IsCheckablePath(installLocation);
                if (!uninstallerCheckable && !locationCheckable)
                {
                    continue;
                }

                var uninstallerMissing = !uninstallerCheckable || !fileSystem.FileExists(uninstaller!);
                var locationMissing = !locationCheckable || !fileSystem.DirectoryExists(fileSystem.ExpandEnvironmentVariables(installLocation!));
                if (uninstallerMissing && locationMissing)
                {
                    yield return new RegistryFinding
                    {
                        Kind = RegistryFindingKind.OrphanedUninstallEntry,
                        Hive = hive,
                        KeyPath = path,
                        Title = $"\"{displayName}\" is listed as installed but is gone",
                        Detail = "Its install folder and uninstaller no longer exist, so it can't be removed from Settings > Apps.",
                        MissingTarget = uninstallerCheckable ? uninstaller : installLocation,
                        Severity = FindingSeverity.Low,
                    };
                }
            }
        }
    }

    private IEnumerable<RegistryFinding> BrokenAppPaths()
    {
        foreach (var hive in new[] { Hive.LocalMachine, Hive.CurrentUser })
        {
            foreach (var sub in registry.GetSubKeyNames(hive, AppPathsKey))
            {
                var path = $@"{AppPathsKey}\{sub}";
                var target = (registry.GetValue(hive, path, "") as string)?.Trim().Trim('"');
                if (string.IsNullOrEmpty(target))
                {
                    continue;
                }

                target = fileSystem.ExpandEnvironmentVariables(target);
                if (CommandLine.IsCheckablePath(target) && !fileSystem.FileExists(target))
                {
                    yield return new RegistryFinding
                    {
                        Kind = RegistryFindingKind.BrokenAppPath,
                        Hive = hive,
                        KeyPath = path,
                        ValueName = "(Default)",
                        Title = $"App path \"{sub}\" points to a missing program",
                        Detail = $"Typing {sub} in Run (Win+R) would fail because {target} is gone.",
                        MissingTarget = target,
                        Severity = FindingSeverity.Low,
                    };
                }
            }
        }
    }

    private IEnumerable<RegistryFinding> MissingSharedDlls()
    {
        foreach (var name in registry.GetValueNames(Hive.LocalMachine, SharedDllsKey))
        {
            var file = fileSystem.ExpandEnvironmentVariables(name);
            if (CommandLine.IsCheckablePath(file) && !fileSystem.FileExists(file))
            {
                yield return new RegistryFinding
                {
                    Kind = RegistryFindingKind.MissingSharedDll,
                    Hive = Hive.LocalMachine,
                    KeyPath = SharedDllsKey,
                    ValueName = name,
                    Title = $"Shared file reference to {Path.GetFileName(file.Replace('\\', '/'))} is stale",
                    Detail = $"Installers track {file} as shared, but it no longer exists.",
                    MissingTarget = file,
                    Severity = FindingSeverity.Info,
                };
            }
        }
    }
}
