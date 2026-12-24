using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Win32;
using SwordFish.Core.Platform;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

/// <summary>
/// Uses the real Recycle Bin and changes its settings, so it only runs on GitHub's throwaway Windows machines.
/// Elsewhere these tests pass without doing anything.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class RecycleBinTests : IDisposable
{
    private static readonly bool Enabled = OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
    private readonly TempFolder _temp = new();

    public void Dispose()
    {
        if (Enabled)
        {
            Configure(nuke: 0, megabytes: 1000);
        }

        _temp.Dispose();
    }

    [Fact]
    public void Recycles_a_file_that_fits()
    {
        if (!Enabled)
        {
            return;
        }

        Configure(nuke: 0, megabytes: 1000);
        var file = CreateFile();

        Assert.True(new WindowsFileDeleter().MoveToRecycleBin(file));
        Assert.False(File.Exists(file));
    }

    [Theory]
    [InlineData(1, 1000)] // bin turned off
    [InlineData(0, 5)] // bin smaller than the file
    public void Keeps_a_file_that_cannot_be_recycled(int nuke, int megabytes)
    {
        if (!Enabled)
        {
            return;
        }

        Configure(nuke, megabytes);
        var file = CreateFile();

        Assert.Throws<IOException>(() => new WindowsFileDeleter().MoveToRecycleBin(file));
        Assert.True(File.Exists(file));
    }

    /// <summary>If the size check misses a case, Windows must still ask. Closing its question keeps the file.</summary>
    [Fact]
    public async Task Windows_asks_before_deleting_a_file_too_big_for_the_bin()
    {
        if (!Enabled)
        {
            return;
        }

        Configure(nuke: 0, megabytes: 5);
        var file = CreateFile();
        var delete = Task.Run(() => WindowsFileDeleter.MoveToRecycleBin(file, checkCapacity: false));

        var seen = new HashSet<string>();
        for (var i = 0; i < 60 && !delete.IsCompleted; i++)
        {
            await Task.Delay(500);
            seen.UnionWith(CloseWindows());
        }

        var outcome = delete.IsCompletedSuccessfully ? $"recycled: {await delete}" : delete.Exception?.InnerException?.Message ?? "still waiting";
        Assert.True(File.Exists(file), $"The file is gone. Outcome: {outcome}. Windows seen: {string.Join(", ", seen)}");
        Assert.NotEmpty(seen);
    }

    private string CreateFile()
    {
        var path = _temp.Sub(Guid.NewGuid().ToString("N") + ".bin");
        File.WriteAllBytes(path, new byte[8 * 1024 * 1024]);
        return path;
    }

    private void Configure(int nuke, int megabytes)
    {
        var volume = new StringBuilder(64);
        Assert.True(GetVolumeNameForVolumeMountPoint(Path.GetPathRoot(_temp.Path)!, volume, volume.Capacity));
        var id = volume.ToString();
        using var key = Registry.CurrentUser.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + id[id.IndexOf('{')..(id.IndexOf('}') + 1)]);
        key.SetValue("NukeOnDelete", nuke, RegistryValueKind.DWord);
        key.SetValue("MaxCapacity", megabytes, RegistryValueKind.DWord);
    }

    /// <summary>Closes every visible window of this process and returns their class and title.</summary>
    private static List<string> CloseWindows()
    {
        var found = new List<string>();
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out var process);
            if (process == Environment.ProcessId && IsWindowVisible(window))
            {
                var name = new StringBuilder(256);
                var title = new StringBuilder(256);
                _ = GetClassName(window, name, name.Capacity);
                _ = GetWindowText(window, title, title.Capacity);
                found.Add($"{name} '{title}'");
                PostMessage(window, 0x0010, 0, 0); // WM_CLOSE
            }

            return true;
        }, 0);
        return found;
    }

    private delegate bool EnumWindowsCallback(nint window, nint parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder text, int length);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int length);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, StringBuilder volume, int length);
}
