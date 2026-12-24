using SwordFish.Core.Platform;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

/// <summary>Runs against real files, on Windows in CI and on any other system locally.</summary>
public sealed class PhysicalFileInventoryTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly PhysicalFileInventory _inventory = new();

    public void Dispose() => _temp.Dispose();

    private string Write(string content, params string[] path)
    {
        var file = _temp.Sub(path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }

    [Fact]
    public void Lists_files_in_subfolders_and_skips_folders_when_asked()
    {
        var a = Write("abc", "a.txt");
        var b = Write("abcd", "sub", "deep", "b.txt");
        Write("x", "skip", "c.txt");

        var found = _inventory.EnumerateFiles(_temp.Path, d => Path.GetFileName(d) == "skip").ToList();

        Assert.Equal(new[] { a, b }.Order(), found.Select(f => f.Path).Order());
        Assert.Equal(_inventory.Get(b), found.Single(f => f.Path == b));
    }

    [Fact]
    public void Missing_folders_and_files_are_not_errors()
    {
        Assert.Empty(_inventory.EnumerateFiles(_temp.Sub("nope"), _ => false));
        Assert.Null(_inventory.Get(_temp.Sub("nope")));
        Assert.Null(_inventory.Hash(_temp.Sub("nope"), null, default));
        Assert.Null(_inventory.GetIdentity(_temp.Sub("nope")));
    }

    [Fact]
    public void Does_not_follow_links()
    {
        Write("abc", "real", "a.txt");
        try
        {
            Directory.CreateSymbolicLink(_temp.Sub("link"), _temp.Sub("real"));
        }
        catch (IOException)
        {
            return; // Windows without the right to create links
        }

        Assert.Single(_inventory.EnumerateFiles(_temp.Path, _ => false));
    }

    [Fact]
    public void Hash_can_cover_only_the_opening_bytes()
    {
        var a = Write("same-A", "a");
        var b = Write("same-B", "b");

        Assert.Equal(_inventory.Hash(a, 5, default), _inventory.Hash(b, 5, default));
        Assert.NotEqual(_inventory.Hash(a, null, default), _inventory.Hash(b, null, default));
    }

    [Fact]
    public void Hard_links_share_an_identity_and_copies_do_not()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var a = Write("abc", "a");
        var copy = Write("abc", "copy");
        Assert.True(CreateHardLink(_temp.Sub("link"), a, 0));

        Assert.NotNull(_inventory.GetIdentity(a));
        Assert.Equal(_inventory.GetIdentity(a), _inventory.GetIdentity(_temp.Sub("link")));
        Assert.Null(_inventory.GetIdentity(copy));
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool CreateHardLink(string name, string existing, nint security);
}
