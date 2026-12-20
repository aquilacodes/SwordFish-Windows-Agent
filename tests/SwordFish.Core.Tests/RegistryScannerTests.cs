using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class RegistryScannerTests
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    private const string AppPaths = @"Software\Microsoft\Windows\CurrentVersion\App Paths";

    private readonly FakeRegistry _registry = new();
    private readonly FakeFileSystem _fs = new();

    private RegistryScanner Scanner => new(_registry, _fs, new StartupScanner(_registry, _fs, new FakeKnownFolders()));

    [Fact]
    public void CleanMachineHasNoFindings() => Assert.Empty(Scanner.Scan());

    [Fact]
    public void ReportsBrokenStartupEntries()
    {
        _registry.Set(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "Gone", @"C:\gone\gone.exe");

        var finding = Assert.Single(Scanner.Scan());

        Assert.Equal(RegistryFindingKind.BrokenStartupEntry, finding.Kind);
        Assert.Equal(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", finding.FullKeyPath);
        Assert.Equal("Gone", finding.ValueName);
    }

    [Fact]
    public void ReportsUninstallEntriesWhoseFolderAndUninstallerAreGone()
    {
        _registry
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp", "DisplayName", "Old App")
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp", "InstallLocation", @"C:\Program Files\OldApp")
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp", "UninstallString", @"""C:\Program Files\OldApp\uninstall.exe"" /S");

        var finding = Assert.Single(Scanner.Scan());

        Assert.Equal(RegistryFindingKind.OrphanedUninstallEntry, finding.Kind);
        Assert.Contains("Old App", finding.Title);
    }

    [Fact]
    public void KeepsUninstallEntriesThatStillHaveTheirFolder()
    {
        _fs.AddDirectory(@"C:\Program Files\Live");
        _registry
            .Set(Hive.LocalMachine, $@"{Uninstall}\Live", "DisplayName", "Live")
            .Set(Hive.LocalMachine, $@"{Uninstall}\Live", "InstallLocation", @"C:\Program Files\Live\")
            .Set(Hive.LocalMachine, $@"{Uninstall}\Live", "UninstallString", @"C:\Program Files\Live\gone-uninstaller.exe");

        Assert.Empty(Scanner.Scan());
    }

    [Fact]
    public void IgnoresMsiHiddenAndSystemEntries()
    {
        _registry
            .Set(Hive.LocalMachine, $@"{Uninstall}\{{GUID}}", "DisplayName", "MSI App")
            .Set(Hive.LocalMachine, $@"{Uninstall}\{{GUID}}", "UninstallString", "MsiExec.exe /X{GUID}")
            .Set(Hive.LocalMachine, $@"{Uninstall}\Hidden", "InstallLocation", @"C:\nowhere")
            .Set(Hive.LocalMachine, $@"{Uninstall}\Sys", "DisplayName", "System bit")
            .Set(Hive.LocalMachine, $@"{Uninstall}\Sys", "SystemComponent", 1)
            .Set(Hive.LocalMachine, $@"{Uninstall}\Sys", "InstallLocation", @"C:\nowhere");

        Assert.Empty(Scanner.Scan());
    }

    [Fact]
    public void ReportsBrokenAppPathsWithExpandedVariables()
    {
        _fs.AddFile(@"C:\Program Files\Good\good.exe");
        _registry
            .Set(Hive.LocalMachine, $@"{AppPaths}\good.exe", "", @"%ProgramFiles%\Good\good.exe")
            .Set(Hive.LocalMachine, $@"{AppPaths}\bad.exe", "", @"""%ProgramFiles%\Bad\bad.exe""");

        var finding = Assert.Single(Scanner.Scan());

        Assert.Equal(RegistryFindingKind.BrokenAppPath, finding.Kind);
        Assert.Equal(@"C:\Program Files\Bad\bad.exe", finding.MissingTarget);
    }

    [Fact]
    public void ReportsMissingSharedDlls()
    {
        const string shared = @"Software\Microsoft\Windows\CurrentVersion\SharedDLLs";
        _fs.AddFile(@"C:\Windows\System32\here.dll");
        _registry
            .Set(Hive.LocalMachine, shared, @"C:\Windows\System32\here.dll", 1)
            .Set(Hive.LocalMachine, shared, @"C:\Program Files\Old\gone.dll", 1);

        var finding = Assert.Single(Scanner.Scan());

        Assert.Equal(RegistryFindingKind.MissingSharedDll, finding.Kind);
        Assert.Equal(FindingSeverity.Info, finding.Severity);
    }
}
