using SwordFish.Core.Scanners;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class CommandLineTests
{
    private readonly FakeFileSystem _fs = new();

    [Theory]
    [InlineData(@"""C:\Program Files\App\app.exe"" --minimized", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\Program Files\App\app.exe -min", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\Tools\tool.exe", @"C:\Tools\tool.exe")]
    [InlineData(@"%ProgramFiles%\App\app.exe /background", @"C:\Program Files\App\app.exe")]
    [InlineData(@"rundll32.exe shell32.dll,Control_RunDLL", "rundll32.exe")]
    [InlineData(@"C:\Program Files\My.exe Tools\run.exe", @"C:\Program Files\My.exe")]
    [InlineData(@"C:\scripts\start.cmd", @"C:\scripts\start.cmd")]
    [InlineData(@"""C:\unterminated\app.exe", @"C:\unterminated\app.exe")]
    public void ExtractsTheExecutable(string command, string expected) =>
        Assert.Equal(expected, CommandLine.ExtractExecutable(command, _fs));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyCommandsGiveNull(string? command) => Assert.Null(CommandLine.ExtractExecutable(command, _fs));

    [Theory]
    [InlineData(@"C:\a.exe", true)]
    [InlineData(@"\\server\share\a.exe", true)]
    [InlineData("rundll32.exe", false)]
    [InlineData(@"system32\a.exe", false)]
    [InlineData(null, false)]
    public void OnlyRootedPathsAreChecked(string? path, bool expected) => Assert.Equal(expected, CommandLine.IsCheckablePath(path));
}
