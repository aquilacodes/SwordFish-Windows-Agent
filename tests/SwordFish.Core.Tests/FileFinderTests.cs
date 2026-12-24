using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class FileFinderTests
{
    private const long Mb = 1024 * 1024;
    private readonly FakeInventory _files = new();
    private readonly FileGuard _guard = new(new FakeKnownFolders(), @"C:\Users\me\AppData\Local\SwordFish");

    private Task<LargeFileResult> Largest(string root = @"C:\", int count = LargeFileFinder.DefaultCount) =>
        new LargeFileFinder(_files, _guard).FindAsync(root, count);

    private Task<DuplicateFileResult> Duplicates(string root = @"C:\", long minimum = DuplicateFileFinder.DefaultMinimumBytes) =>
        new DuplicateFileFinder(_files, _guard).FindAsync(root, minimum);

    [Fact]
    public async Task Largest_returns_20_by_default_biggest_first()
    {
        for (var i = 1; i <= 50; i++)
        {
            _files.Add($@"C:\Users\me\f{i}.bin", i);
        }

        var result = await Largest();

        Assert.Equal(Enumerable.Range(31, 20).Reverse().Select(i => (long)i), result.Files.Select(f => f.Length));
        Assert.Equal(50, result.FilesChecked);
    }

    [Fact]
    public async Task Largest_honours_the_requested_count()
    {
        _files.Add(@"C:\a", 1).Add(@"C:\b", 2).Add(@"C:\c", 3);

        Assert.Equal([@"C:\c", @"C:\b"], (await Largest(count: 2)).Files.Select(f => f.Path));
    }

    [Fact]
    public async Task Largest_never_lists_system_program_or_own_files()
    {
        _files.Add(@"C:\pagefile.sys", 900).Add(@"C:\Windows\big.dll", 900).Add(@"C:\Program Files\App\app.pak", 900)
            .Add(@"C:\Users\other\NTUSER.DAT", 900).Add(@"C:\Users\me\AppData\Local\SwordFish\Quarantine\x", 900)
            .Add(@"C:\Users\me\film.mkv", 5);

        Assert.Equal([@"C:\Users\me\film.mkv"], (await Largest()).Files.Select(f => f.Path));
        Assert.Empty((await Largest(@"C:\Windows")).Files);
    }

    [Fact]
    public async Task Duplicates_need_identical_content_not_just_size_or_opening_bytes()
    {
        _files.Add(@"C:\d\a.jpg", 2 * Mb, "x|1").Add(@"C:\d\b.jpg", 2 * Mb, "x|1")
            .Add(@"C:\d\same-start.jpg", 2 * Mb, "x|2").Add(@"C:\d\same-size.jpg", 2 * Mb, "y|1");

        var group = Assert.Single((await Duplicates()).Groups);

        Assert.Equal([@"C:\d\a.jpg", @"C:\d\b.jpg"], group.Copies.Select(c => c.Path));
        Assert.Equal(2 * Mb, group.WastedBytes);
        Assert.DoesNotContain(@"C:\d\same-size.jpg", _files.FullyRead);
    }

    [Fact]
    public async Task Duplicates_ignore_small_files_app_folders_hard_links_and_unreadable_files()
    {
        _files.Add(@"C:\d\s1", 10, "s").Add(@"C:\d\s2", 10, "s")
            .Add(@"C:\Users\me\AppData\Roaming\a", 2 * Mb, "a").Add(@"C:\d\a", 2 * Mb, "a").Add(@"C:\d\node_modules\a", 2 * Mb, "a").Add(@"C:\d\.git\a", 2 * Mb, "a")
            .Add(@"C:\d\link1", 3 * Mb, "l").Add(@"C:\d\link2", 3 * Mb, "l")
            .Add(@"C:\d\u1", 4 * Mb, "u").Add(@"C:\d\u2", 4 * Mb, "u");
        _files.Identities[@"C:\d\link1"] = _files.Identities[@"C:\d\link2"] = "same";
        _files.Unreadable.Add(@"C:\d\u2");

        Assert.Empty((await Duplicates()).Groups);
        Assert.Single((await Duplicates(minimum: 0)).Groups);
    }

    [Fact]
    public async Task Duplicates_suggest_keeping_the_original()
    {
        var later = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _files.Add(@"C:\Users\me\Downloads\p.jpg", 2 * Mb, "p").Add(@"C:\Users\me\Pictures\p (1).jpg", 2 * Mb, "p")
            .Add(@"C:\Users\me\Pictures\p.jpg", 2 * Mb, "p").Add(@"C:\p.jpg", 2 * Mb, "p", later);

        var copies = Assert.Single((await Duplicates()).Groups).Copies.Select(c => c.Path);

        Assert.Equal([@"C:\Users\me\Pictures\p.jpg", @"C:\Users\me\Pictures\p (1).jpg", @"C:\p.jpg", @"C:\Users\me\Downloads\p.jpg"], copies);
    }

    [Fact]
    public async Task Duplicates_are_ordered_by_wasted_space()
    {
        _files.Add(@"C:\big1", 5 * Mb, "b").Add(@"C:\big2", 5 * Mb, "b");
        for (var i = 0; i < 4; i++)
        {
            _files.Add($@"C:\many{i}", 2 * Mb, "m");
        }

        var result = await Duplicates();

        Assert.Equal([6 * Mb, 5 * Mb], result.Groups.Select(g => g.WastedBytes));
        Assert.Equal(11 * Mb, result.WastedBytes);
    }

    [Fact]
    public async Task Finding_can_be_cancelled()
    {
        _files.Add(@"C:\a", 1);
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new LargeFileFinder(_files, _guard).FindAsync(@"C:\", cancellationToken: cancel.Token));
    }

    [Theory]
    [InlineData(@"C:\Windows", true)]
    [InlineData(@"c:\windows\System32\x.dll", true)]
    [InlineData(@"D:\Program Files (x86)\Steam\x", true)]
    [InlineData(@"\\?\C:\Windows\x", true)]
    [InlineData(@"C:\Users\me\..\..\Windows\x", true)]
    [InlineData("", true)]
    [InlineData(@"C:\", false)]
    [InlineData(@"C:\WindowsBackup\x", false)]
    [InlineData(@"C:\Users\me\Windows\x.iso", false)]
    [InlineData(@"C:\Users\me\AppData\Local\SwordFishing\x", false)]
    public void Guard_protects_system_locations(string path, bool isProtected) =>
        Assert.Equal(isProtected, _guard.IsProtected(path));
}
