using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;
using SwordFish.Core.Platform;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public sealed class TuneUpTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeRegistry _registry = new();
    private readonly FakeRestorePoints _restore = new();
    private readonly string _junkFile;

    public TuneUpTests()
    {
        _registry.Set(Hive.CurrentUser, StartupScanner.RunKey, "Gone", @"C:\gone\gone.exe");
        _junkFile = _temp.Sub("user", "AppData", "Temp", "old.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(_junkFile)!);
        File.WriteAllBytes(_junkFile, new byte[100]);
        File.SetLastWriteTimeUtc(_junkFile, DateTime.UtcNow.AddDays(-3));
    }

    public void Dispose() => _temp.Dispose();

    private TuneUp Create(IFileOperations? ops = null)
    {
        ops ??= new PhysicalFileOperations();
        return new TuneUp(
            new JunkCleaner(new PhysicalFileSystem(), ops, new Quarantine(_temp.Sub("quarantine"), ops)),
            new RegistryCleaner(_registry, new SafeChangeExecutor(_restore, new FakeBackup(), _temp.Sub("backups"))));
    }

    private IReadOnlyList<JunkCategory> Junk =>
        [new() { Id = "user-temp", Name = "Temp", Description = "", Paths = [Path.GetDirectoryName(_junkFile)!] }];

    private static IReadOnlyList<RegistryFinding> Findings =>
    [
        new()
        {
            Kind = RegistryFindingKind.BrokenStartupEntry, Hive = Hive.CurrentUser, KeyPath = StartupScanner.RunKey,
            ValueName = "Gone", Title = "Gone", Detail = "",
        },
    ];

    [Fact]
    public async Task FixesBothAndMakesTheRestorePointBeforeAnythingChanges()
    {
        var junkWasThere = false;
        _restore.OnCreate = () => junkWasThere = File.Exists(_junkFile);

        var result = await Create().RunAsync(Junk, Findings);

        Assert.True(junkWasThere);
        Assert.False(File.Exists(_junkFile));
        Assert.Null(_registry.GetValue(Hive.CurrentUser, StartupScanner.RunKey, "Gone"));
        Assert.Equal((1, 1), (result.Junk!.MovedFiles, result.RegistryRemoved));
        Assert.True(result.ChangedAnything);
        Assert.False(result.HasErrors);
    }

    [Fact]
    public async Task OnlyTouchesWhatWasChosen()
    {
        var junkOnly = await Create().RunAsync(Junk, []);
        Assert.Null(junkOnly.Registry);
        Assert.Equal(0, _restore.Calls);
        Assert.Empty(_registry.Writes);

        var nothing = await Create().RunAsync([], []);
        Assert.False(nothing.ChangedAnything);
        Assert.False(nothing.HasErrors);
    }

    [Fact]
    public async Task StillCleansJunkWhenTheRestorePointFails()
    {
        _restore.Succeeds = false;

        var result = await Create().RunAsync(Junk, Findings);

        Assert.Empty(_registry.Writes);
        Assert.Contains("System Protection is off", result.RegistryError);
        Assert.Equal(1, result.Junk!.MovedFiles);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public async Task ReportsAJunkFailureWithoutLosingTheRegistryResult()
    {
        var result = await Create(new BrokenOperations()).RunAsync(Junk, Findings);

        Assert.Equal("disk failure", result.JunkError);
        Assert.Equal(1, result.RegistryRemoved);
        Assert.True(result.HasErrors);
    }

    private sealed class BrokenOperations : IFileOperations
    {
        public void Move(string source, string destination) => throw new InvalidOperationException("disk failure");

        public void DeleteDirectory(string path)
        {
        }
    }
}
