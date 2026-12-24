using Microsoft.Extensions.Time.Testing;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;
using SwordFish.Core.Platform;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

/// <summary>Runs against a throwaway temp folder, because moving files is the point.</summary>
public sealed class JunkCleanerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new(Now);
    private readonly PhysicalFileOperations _ops = new();

    public void Dispose() => _temp.Dispose();

    private Quarantine Quarantine => new(_temp.Sub("quarantine"), _ops, _clock);

    private JunkCleaner Cleaner => new(new PhysicalFileSystem(), _ops, Quarantine, _clock);

    private string Junk => _temp.Sub("user", "AppData", "Temp");

    private string Write(string relative, int bytes, TimeSpan age)
    {
        var path = Path.Combine(Junk, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
        File.SetLastWriteTimeUtc(path, (Now - age).UtcDateTime);
        return path;
    }

    private JunkCategory Category(string? root = null) => new()
    {
        Id = "user-temp",
        Name = "Your temporary files",
        Description = "",
        Paths = [root ?? Junk],
    };

    [Fact]
    public async Task MovesOldFilesToQuarantineAndLeavesNewOnes()
    {
        var old = Write("old.tmp", 100, TimeSpan.FromDays(3));
        var nested = Write(Path.Combine("a", "b", "nested.tmp"), 50, TimeSpan.FromDays(10));
        var fresh = Write("fresh.tmp", 10, TimeSpan.FromHours(1));

        var result = await Cleaner.CleanAsync([Category()]);

        Assert.Equal(2, result.MovedFiles);
        Assert.Equal(150, result.MovedBytes);
        Assert.False(File.Exists(old));
        Assert.False(File.Exists(nested));
        Assert.True(File.Exists(fresh));
        Assert.All(result.Batch!.Files, f => Assert.True(File.Exists(f.QuarantinePath)));
    }

    [Fact]
    public async Task CleanupCanBeUndone()
    {
        var old = Write(Path.Combine("dir", "old.tmp"), 100, TimeSpan.FromDays(3));
        await Cleaner.CleanAsync([Category()]);

        var batch = Assert.Single(Quarantine.List());
        var (restored, skipped) = Quarantine.Restore(batch);

        Assert.Equal((1, 0), (restored, skipped));
        Assert.True(File.Exists(old));
        Assert.Empty(Quarantine.List());
    }

    [Fact]
    public async Task RestoreNeverOverwritesANewerFile()
    {
        var old = Write("same.tmp", 100, TimeSpan.FromDays(3));
        await Cleaner.CleanAsync([Category()]);
        await File.WriteAllTextAsync(old, "new content");

        var (restored, skipped) = Quarantine.Restore(Assert.Single(Quarantine.List()));

        Assert.Equal((0, 1), (restored, skipped));
        Assert.Equal("new content", await File.ReadAllTextAsync(old));
    }

    [Fact]
    public async Task ExpiredBatchesArePurged()
    {
        Write("old.tmp", 100, TimeSpan.FromDays(3));
        await Cleaner.CleanAsync([Category()]);

        Assert.Equal(0, Quarantine.PurgeExpired());
        _clock.Advance(Quarantine.RetentionPeriod + TimeSpan.FromMinutes(1));

        Assert.Equal(100, Quarantine.PurgeExpired());
        Assert.Empty(Quarantine.List());
    }

    [Fact]
    public async Task NothingToCleanMakesNoBatch()
    {
        Write("fresh.tmp", 10, TimeSpan.FromMinutes(5));

        var result = await Cleaner.CleanAsync([Category()]);

        Assert.Equal(0, result.MovedFiles);
        Assert.Null(result.Batch);
        Assert.Empty(Quarantine.List());
    }

    /// <summary>Stops the clean-up part-way, like SwordFish being closed or crashing.</summary>
    private sealed class DiesAfter(int moves) : IFileOperations
    {
        private readonly PhysicalFileOperations _real = new();
        private int _moves;

        public void Move(string source, string destination)
        {
            if (_moves++ == moves)
            {
                throw new InvalidOperationException("closed");
            }

            _real.Move(source, destination);
        }

        public void DeleteDirectory(string path) => _real.DeleteDirectory(path);
    }

    private async Task InterruptCleaningAsync(int afterMoves)
    {
        var cleaner = new JunkCleaner(new PhysicalFileSystem(), new DiesAfter(afterMoves), Quarantine, _clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cleaner.CleanAsync([Category()]));
    }

    [Fact]
    public async Task InterruptedCleanupCanStillBeUndone()
    {
        string[] files = [Write("a.tmp", 10, TimeSpan.FromDays(3)), Write("b.tmp", 10, TimeSpan.FromDays(3)), Write("c.tmp", 10, TimeSpan.FromDays(3))];

        await InterruptCleaningAsync(afterMoves: 2);

        var batch = Assert.Single(Quarantine.List());
        Assert.Equal(2, batch.Files.Count);
        Assert.Equal(20, batch.TotalBytes);
        Assert.Equal((2, 0), Quarantine.Restore(batch));
        Assert.All(files, f => Assert.True(File.Exists(f)));
        Assert.Empty(Quarantine.List());
    }

    private sealed class DuringMove(Action action) : IFileOperations
    {
        private readonly PhysicalFileOperations _real = new();

        public void Move(string source, string destination)
        {
            _real.Move(source, destination);
            action();
        }

        public void DeleteDirectory(string path) => _real.DeleteDirectory(path);
    }

    [Fact]
    public async Task ACleanupThatIsStillRunningIsNotListed()
    {
        Write("a.tmp", 10, TimeSpan.FromDays(3));
        var listed = -1;
        var cleaner = new JunkCleaner(new PhysicalFileSystem(), new DuringMove(() => listed = Quarantine.List().Count), Quarantine, _clock);

        await cleaner.CleanAsync([Category()]);

        Assert.Equal(0, listed);
        Assert.Single(Quarantine.List());
    }

    [Fact]
    public async Task InterruptedCleanupExpiresLikeAnyOther()
    {
        Write("a.tmp", 10, TimeSpan.FromDays(3));
        Write("b.tmp", 10, TimeSpan.FromDays(3));
        await InterruptCleaningAsync(afterMoves: 1);

        _clock.Advance(Quarantine.RetentionPeriod + TimeSpan.FromMinutes(1));

        Assert.Equal(10, Quarantine.PurgeExpired());
        Assert.Empty(Quarantine.List());
    }

    [Fact]
    public void RefusesShallowRoots()
    {
        // A drive root or a top-level folder is never treated as a junk folder.
        Assert.False(JunkCleaner.IsSafeRoot(Path.GetPathRoot(_temp.Path)!));
        Assert.False(JunkCleaner.IsSafeRoot(Path.Combine(Path.GetPathRoot(_temp.Path)!, "Windows")));
        Assert.True(JunkCleaner.IsSafeRoot(Junk));
    }
}
