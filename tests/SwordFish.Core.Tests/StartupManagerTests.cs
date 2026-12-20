using Microsoft.Extensions.Time.Testing;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public sealed class StartupManagerTests : IDisposable
{
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();
    private readonly FakeRegistry _registry = new();
    private readonly FakeRestorePoints _restore = new();
    private readonly FakeBackup _backup = new();
    private readonly FakeTimeProvider _clock = new(Now);

    public void Dispose() => _temp.Dispose();

    private StartupManager Manager => new(_registry, _registry, new SafeChangeExecutor(_restore, _backup, _temp.Path, _clock), _clock);

    private static StartupItem Item(StartupSource source = StartupSource.RegistryRun, StartupScope scope = StartupScope.CurrentUser, bool is32 = false, string entry = "Chat") => new()
    {
        Name = Path.GetFileNameWithoutExtension(entry),
        EntryName = entry,
        Command = @"C:\chat.exe",
        Source = source,
        Scope = scope,
        Location = "x",
        Is32Bit = is32,
    };

    [Fact]
    public async Task DisablingWritesTheSameFlagAsTaskManager()
    {
        var outcome = await Manager.SetEnabledAsync(Item(), enabled: false);

        Assert.True(outcome.Applied);
        var value = Assert.IsType<byte[]>(_registry.GetValue(Hive.CurrentUser, $@"{Approved}\Run", "Chat"));
        Assert.Equal(12, value.Length);
        Assert.Equal(0x03, value[0]);
        Assert.Equal(Now.UtcDateTime.ToFileTimeUtc(), BitConverter.ToInt64(value, 4));

        // The scanner now reads it as disabled.
        _registry.Set(Hive.CurrentUser, StartupScanner.RunKey, "Chat", @"C:\chat.exe");
        Assert.False(Assert.Single(new StartupScanner(_registry, new FakeFileSystem(), new FakeKnownFolders()).Scan()).IsEnabled);
    }

    [Fact]
    public async Task EnablingWritesTheEnabledFlag()
    {
        await Manager.SetEnabledAsync(Item(), enabled: true);

        Assert.Equal(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, _registry.GetValue(Hive.CurrentUser, $@"{Approved}\Run", "Chat"));
    }

    [Theory]
    [InlineData(StartupSource.RegistryRun, StartupScope.CurrentUser, false, Hive.CurrentUser, "Run")]
    [InlineData(StartupSource.RegistryRun, StartupScope.AllUsers, false, Hive.LocalMachine, "Run")]
    [InlineData(StartupSource.RegistryRun, StartupScope.AllUsers, true, Hive.LocalMachine, "Run32")]
    [InlineData(StartupSource.StartupFolder, StartupScope.CurrentUser, false, Hive.CurrentUser, "StartupFolder")]
    [InlineData(StartupSource.StartupFolder, StartupScope.AllUsers, false, Hive.LocalMachine, "StartupFolder")]
    public async Task BacksUpAndWritesTheRightKey(StartupSource source, StartupScope scope, bool is32, Hive hive, string sub)
    {
        await Manager.SetEnabledAsync(Item(source, scope, is32, "Notes.lnk"), enabled: false);

        Assert.Equal((hive, $@"{Approved}\{sub}"), Assert.Single(_backup.Exported));
        Assert.Equal([$@"set {hive}\{Approved}\{sub}\Notes.lnk"], _registry.Writes);
    }

    [Fact]
    public async Task DoesNotNeedARestorePoint()
    {
        _restore.Succeeds = false;

        Assert.True((await Manager.SetEnabledAsync(Item(), enabled: false)).Applied);
        Assert.Equal(0, _restore.Calls);
    }

    [Fact]
    public async Task RefusesWhenTheBackupFails()
    {
        _backup.Succeeds = false;

        var outcome = await Manager.SetEnabledAsync(Item(), enabled: false);

        Assert.False(outcome.Applied);
        Assert.Empty(_registry.Writes);
    }

    [Fact]
    public async Task UndoRemovesAFlagThatDidNotExistBefore()
    {
        var outcome = await Manager.SetEnabledAsync(Item(entry: "Chat \"Pro\""), enabled: false);

        var extra = await File.ReadAllTextAsync(Path.Combine(outcome.BackupFolder, "zz-undo-extra.reg"));
        Assert.Contains(@"[HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run]", extra);
        Assert.Contains("\"Chat \\\"Pro\\\"\"=-", extra);
    }

    [Fact]
    public async Task UndoNeedsNoExtraStepWhenAFlagExisted()
    {
        _registry.Set(Hive.CurrentUser, $@"{Approved}\Run", "Chat", new byte[12]);

        var outcome = await Manager.SetEnabledAsync(Item(), enabled: false);

        Assert.False(File.Exists(Path.Combine(outcome.BackupFolder, "zz-undo-extra.reg")));
    }

    [Fact]
    public async Task RunOnceCannotBeToggled() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Manager.SetEnabledAsync(Item(StartupSource.RegistryRunOnce), enabled: false));
}
