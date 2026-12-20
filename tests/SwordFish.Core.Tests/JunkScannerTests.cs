using Microsoft.Extensions.Time.Testing;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class JunkScannerTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeFileSystem _fs = new();
    private readonly FakeKnownFolders _folders = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(Now));

    [Fact]
    public void CountsOnlyOldFilesAsReclaimable()
    {
        _fs.AddFile($@"{_folders.UserTemp}\old.tmp", 1_000, Now.AddDays(-3))
           .AddFile($@"{_folders.UserTemp}\sub\older.tmp", 500, Now.AddDays(-30))
           .AddFile($@"{_folders.UserTemp}\fresh.tmp", 200, Now.AddHours(-1));

        var temp = new JunkScanner(_fs, _folders, _clock).Scan().Single(c => c.Id == "user-temp");

        Assert.Equal(3, temp.FileCount);
        Assert.Equal(1_700, temp.TotalBytes);
        Assert.Equal(2, temp.ReclaimableFileCount);
        Assert.Equal(1_500, temp.ReclaimableBytes);
    }

    [Fact]
    public void ThumbnailCacheCountsOnlyThumbcacheFiles()
    {
        var explorer = @"C:\Users\me\AppData\Local\Microsoft\Windows\Explorer";
        _fs.AddFile($@"{explorer}\thumbcache_256.db", 4_000)
           .AddFile($@"{explorer}\iconcache_16.db", 9_000);

        var thumbs = new JunkScanner(_fs, _folders, _clock).Scan().Single(c => c.Id == "thumbnail-cache");

        Assert.Equal(4_000, thumbs.TotalBytes);
    }

    [Fact]
    public void MissingFoldersGiveEmptyCategories()
    {
        var results = new JunkScanner(_fs, new FakeKnownFolders { UserTemp = null }, _clock).Scan();

        Assert.NotEmpty(results);
        Assert.All(results, c => Assert.Equal(0, c.TotalBytes));
        Assert.Empty(results.Single(c => c.Id == "user-temp").Paths);
    }

    [Fact]
    public void MarksSystemCategoriesAsNeedingAdmin()
    {
        var results = new JunkScanner(_fs, _folders, _clock).Scan();

        Assert.True(results.Single(c => c.Id == "windows-temp").RequiresAdmin);
        Assert.False(results.Single(c => c.Id == "user-temp").RequiresAdmin);
        Assert.Equal(@"C:\Windows\SoftwareDistribution\Download", results.Single(c => c.Id == "update-cache").Paths.Single());
    }

    [Fact]
    public void HonoursCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => new JunkScanner(_fs, _folders, _clock).Scan(cts.Token));
    }
}
