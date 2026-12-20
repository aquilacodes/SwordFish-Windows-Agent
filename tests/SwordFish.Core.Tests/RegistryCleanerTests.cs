using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public sealed class RegistryCleanerTests : IDisposable
{
    private const string Uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    private readonly TempFolder _temp = new();
    private readonly FakeRegistry _registry = new();
    private readonly FakeFileSystem _fs = new();
    private readonly FakeRestorePoints _restore = new();
    private readonly FakeBackup _backup = new();

    public void Dispose() => _temp.Dispose();

    private RegistryCleaner Cleaner => new(_registry, new SafeChangeExecutor(_restore, _backup, _temp.Path));

    private IReadOnlyList<RegistryFinding> Scan() =>
        new RegistryScanner(_registry, _fs, new StartupScanner(_registry, _fs, new FakeKnownFolders())).Scan();

    private void SeedLeftovers()
    {
        _registry
            .Set(Hive.CurrentUser, StartupScanner.RunKey, "Gone", @"C:\gone\gone.exe")
            .Set(Hive.CurrentUser, StartupScanner.RunKey, "Keep", "rundll32.exe x.dll,Run")
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp", "DisplayName", "Old App")
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp", "InstallLocation", @"C:\Program Files\OldApp")
            .Set(Hive.LocalMachine, $@"{Uninstall}\OldApp\Sub", "x", "y")
            .Set(Hive.LocalMachine, RegistryScanner.SharedDllsKey, @"C:\gone.dll", 1);
    }

    [Fact]
    public async Task RemovesWhatTheScannerFoundAndNothingElse()
    {
        SeedLeftovers();
        var findings = Scan();
        Assert.Equal(3, findings.Count);

        var result = await Cleaner.RemoveAsync(findings);

        Assert.True(result.Outcome.Applied);
        Assert.Equal(3, result.Removed);
        Assert.Empty(Scan());
        Assert.NotNull(_registry.GetValue(Hive.CurrentUser, StartupScanner.RunKey, "Keep"));
        Assert.False(_registry.KeyExists(Hive.LocalMachine, $@"{Uninstall}\OldApp\Sub"));
        Assert.Equal(3, _registry.Writes.Count);
    }

    [Fact]
    public async Task BacksUpEachAffectedKeyOnce()
    {
        SeedLeftovers();

        await Cleaner.RemoveAsync(Scan());

        Assert.Equal(1, _restore.Calls);
        Assert.Equal(3, _backup.Exported.Count);
        Assert.Contains((Hive.LocalMachine, $@"{Uninstall}\OldApp"), _backup.Exported);
    }

    [Fact]
    public async Task RefusesWithoutARestorePoint()
    {
        SeedLeftovers();
        _restore.Succeeds = false;

        var result = await Cleaner.RemoveAsync(Scan());

        Assert.False(result.Outcome.Applied);
        Assert.Empty(_registry.Writes);
        Assert.Equal(3, Scan().Count);
    }

    [Fact]
    public async Task KeepsGoingWhenOneItemIsDenied()
    {
        SeedLeftovers();
        _registry.DenyWritesUnder = Uninstall;

        var result = await Cleaner.RemoveAsync(Scan());

        Assert.True(result.Outcome.Applied);
        Assert.Equal(2, result.Removed);
        Assert.Contains("Old App", Assert.Single(result.Failures));
    }

    [Theory]
    [InlineData(RegistryFindingKind.OrphanedUninstallEntry, @"Software\Microsoft\Windows\CurrentVersion\Uninstall", null)]
    [InlineData(RegistryFindingKind.OrphanedUninstallEntry, @"Software\Microsoft\Windows\CurrentVersion\Uninstall\A\B", null)]
    [InlineData(RegistryFindingKind.BrokenAppPath, @"Software\Microsoft", null)]
    [InlineData(RegistryFindingKind.BrokenStartupEntry, @"Software\Microsoft\Windows\CurrentVersion", "x")]
    [InlineData(RegistryFindingKind.BrokenStartupEntry, @"Software\Microsoft\Windows\CurrentVersion\Run", null)]
    [InlineData(RegistryFindingKind.MissingSharedDll, @"System\CurrentControlSet\Services", "x")]
    public async Task RefusesKeysOutsideTheCleanedLocations(RegistryFindingKind kind, string keyPath, string? valueName)
    {
        var finding = new RegistryFinding { Kind = kind, Hive = Hive.LocalMachine, KeyPath = keyPath, ValueName = valueName, Title = "t", Detail = "d" };

        await Assert.ThrowsAsync<InvalidOperationException>(() => Cleaner.RemoveAsync([finding]));
        Assert.Empty(_registry.Writes);
        Assert.Equal(0, _restore.Calls);
    }
}
