using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class FileRemoverTests
{
    private readonly FakeInventory _files = new();

    private Task<FileRemovalResult> Remove(RemovalMode mode, params FileRemoval[] removals) =>
        new FileRemover(_files, _files, new FileGuard(new FakeKnownFolders())).RemoveAsync(removals, mode);

    private FileEntry Add(string path, string content = "")
    {
        _files.Add(path, 100, content);
        return _files.Get(path)!.Value;
    }

    [Fact]
    public async Task Uses_the_chosen_way_to_delete()
    {
        var a = Add(@"C:\d\a");
        var b = Add(@"C:\d\b");

        var recycled = await Remove(RemovalMode.RecycleBin, new FileRemoval(a));
        await Remove(RemovalMode.Permanent, new FileRemoval(b));

        Assert.Equal([a.Path], _files.Recycled);
        Assert.Equal([b.Path], _files.Deleted);
        Assert.Equal(100, recycled.RemovedBytes);
    }

    [Fact]
    public async Task Reports_files_that_did_not_reach_the_recycle_bin()
    {
        var a = Add(@"C:\d\a");
        var big = Add(@"C:\d\big");
        _files.TooBigForBin.Add(big.Path);

        Assert.Equal(1, (await Remove(RemovalMode.RecycleBin, new(a), new(big))).NotRecycled);
    }

    [Fact]
    public async Task Keeps_files_that_changed_disappeared_or_are_protected()
    {
        var changed = Add(@"C:\d\changed");
        _files.Add(changed.Path, 100, modified: DateTime.UtcNow);
        var gone = new FileEntry(@"C:\d\gone", 1, default);
        var system = Add(@"C:\Windows\x");

        var result = await Remove(RemovalMode.Permanent, new(changed), new(gone), new(system));

        Assert.Empty(_files.Deleted);
        Assert.Empty(result.Removed);
        Assert.Equal(3, result.Failures.Count);
    }

    [Fact]
    public async Task One_failure_does_not_stop_the_rest()
    {
        var locked = Add(@"C:\d\locked");
        var free = Add(@"C:\d\free");
        _files.Undeletable.Add(locked.Path);

        var result = await Remove(RemovalMode.RecycleBin, new(locked), new(free));

        Assert.Equal([free], result.Removed);
        Assert.Equal(locked.Path, Assert.Single(result.Failures).Path);
    }

    [Fact]
    public async Task Never_removes_the_last_copy_of_a_duplicate()
    {
        FileEntry[] copies = [Add(@"C:\d\1"), Add(@"C:\d\2")];

        var all = await Remove(RemovalMode.Permanent, new(copies[0], copies), new(copies[1], copies));
        Assert.Equal(2, all.Failures.Count);

        // The copy that would be kept was edited since the scan, so it isn't a copy any more.
        _files.Add(copies[0].Path, 100, modified: DateTime.UtcNow);
        Assert.Empty((await Remove(RemovalMode.Permanent, new FileRemoval(copies[1], copies))).Removed);
        Assert.Empty(_files.Deleted);
    }

    [Fact]
    public async Task Removes_extra_copies_when_one_is_kept()
    {
        FileEntry[] copies = [Add(@"C:\d\1"), Add(@"C:\d\2"), Add(@"C:\d\3")];

        await Remove(RemovalMode.RecycleBin, new(copies[1], copies), new(copies[2], copies));

        Assert.Equal([copies[1].Path, copies[2].Path], _files.Recycled);
    }
}
