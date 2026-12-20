using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public sealed class BackupHistoryTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeBackup _backup = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task ListsChangesAndUndoesThemInOrder()
    {
        var executor = new SafeChangeExecutor(new FakeRestorePoints(), _backup, _temp.Path);
        await executor.ExecuteAsync(new ChangePlan
        {
            Description = "Disable Chat",
            RegistryKeys = [(Hive.CurrentUser, @"Software\A"), (Hive.LocalMachine, @"Software\B")],
            ExtraUndoReg = SafeChangeExecutor.DeleteValuesReg(Hive.CurrentUser, @"Software\A", ["Chat"]),
        }, _ => Task.CompletedTask);

        var history = new BackupHistory(_temp.Path, _backup);
        var entry = Assert.Single(history.List());
        Assert.Equal("Disable Chat", entry.Description);
        Assert.True(entry.Applied);
        Assert.False(entry.Undone);

        var result = await history.UndoAsync(entry);

        Assert.True(result.Succeeded);
        Assert.Equal(3, _backup.Imported.Count);
        Assert.Equal("zz-undo-extra.reg", _backup.Imported[^1]);
        Assert.True(Assert.Single(history.List()).Undone);
    }

    [Fact]
    public void MissingFolderOrDamagedManifestListsNothing()
    {
        Assert.Empty(new BackupHistory(_temp.Sub("missing"), _backup).List());
        Directory.CreateDirectory(_temp.Sub("damaged"));
        File.WriteAllText(_temp.Sub("damaged", "manifest.json"), "{ not json");
        Assert.Empty(new BackupHistory(_temp.Path, _backup).List());
    }

    [Fact]
    public void DeleteValuesRegEscapesNames()
    {
        var reg = SafeChangeExecutor.DeleteValuesReg(Hive.LocalMachine, @"Software\X", [@"a\b", "", "q\"t"]);

        Assert.Equal(
            "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\Software\\X]\r\n\"a\\\\b\"=-\r\n@=-\r\n\"q\\\"t\"=-\r\n",
            reg);
    }
}
