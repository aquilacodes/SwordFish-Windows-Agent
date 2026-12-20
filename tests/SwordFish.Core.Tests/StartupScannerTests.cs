using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class StartupScannerTests
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    private readonly FakeRegistry _registry = new();
    private readonly FakeFileSystem _fs = new();
    private readonly FakeKnownFolders _folders = new();

    private StartupScanner Scanner => new(_registry, _fs, _folders);

    [Fact]
    public void ReadsRunKeysFromBothHives()
    {
        _fs.AddFile(@"C:\Program Files\Chat\chat.exe").AddFile(@"C:\Program Files\Sync\sync.exe");
        _registry
            .Set(Hive.CurrentUser, Run, "Chat", @"""C:\Program Files\Chat\chat.exe"" --tray")
            .Set(Hive.LocalMachine, Run, "Sync", @"C:\Program Files\Sync\sync.exe");

        var items = Scanner.Scan();

        Assert.Collection(items,
            chat =>
            {
                Assert.Equal("Chat", chat.Name);
                Assert.Equal(StartupScope.CurrentUser, chat.Scope);
                Assert.Equal(@"C:\Program Files\Chat\chat.exe", chat.TargetPath);
                Assert.True(chat.TargetExists);
                Assert.True(chat.IsEnabled);
            },
            sync => Assert.Equal(StartupScope.AllUsers, sync.Scope));
    }

    [Fact]
    public void FlagsEntriesWhoseProgramIsMissing()
    {
        _registry.Set(Hive.CurrentUser, Run, "Gone", @"C:\Old\gone.exe");

        var item = Assert.Single(Scanner.Scan());

        Assert.True(item.IsBroken);
    }

    [Fact]
    public void DoesNotJudgeProgramsResolvedThroughPath()
    {
        _registry.Set(Hive.CurrentUser, Run, "Helper", "rundll32.exe helper.dll,Start");

        var item = Assert.Single(Scanner.Scan());

        Assert.Null(item.TargetExists);
        Assert.False(item.IsBroken);
    }

    [Theory]
    [InlineData(0x02, true)]
    [InlineData(0x06, true)]
    [InlineData(0x03, false)]
    [InlineData(0x07, false)]
    public void HonoursTaskManagerEnabledState(byte flag, bool expectedEnabled)
    {
        _registry
            .Set(Hive.CurrentUser, Run, "Chat", @"C:\chat.exe")
            .Set(Hive.CurrentUser, $@"{Approved}\Run", "Chat", new byte[] { flag, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });

        Assert.Equal(expectedEnabled, Assert.Single(Scanner.Scan()).IsEnabled);
    }

    [Fact]
    public void Reads32BitEntriesAndStartupFolders()
    {
        _registry.Set(Hive.LocalMachine, @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Old32", @"C:\x86\old.exe");
        _fs.AddFile($@"{_folders.UserStartup}\Notes.lnk").AddFile($@"{_folders.UserStartup}\desktop.ini");
        _registry.Set(Hive.CurrentUser, $@"{Approved}\StartupFolder", "Notes.lnk", new byte[] { 3, 0, 0, 0 });

        var items = Scanner.Scan();

        Assert.Equal(2, items.Count);
        var notes = items.Single(i => i.Name == "Notes");
        Assert.Equal(StartupSource.StartupFolder, notes.Source);
        Assert.False(notes.IsEnabled);
        Assert.True(items.Single(i => i.Name == "Old32").Is32Bit);
    }

    [Fact]
    public void SkipsEmptyAndNonStringValues()
    {
        _registry.Set(Hive.CurrentUser, Run, "Empty", "").Set(Hive.CurrentUser, Run, "Number", 5);

        Assert.Empty(Scanner.Scan());
    }
}
