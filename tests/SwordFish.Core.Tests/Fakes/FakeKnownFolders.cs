using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Tests.Fakes;

public sealed class FakeKnownFolders : IKnownFolders
{
    public string? UserStartup { get; init; } = @"C:\Users\me\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup";

    public string? CommonStartup { get; init; } = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp";

    public string? UserTemp { get; init; } = @"C:\Users\me\AppData\Local\Temp";

    public string? WindowsDirectory { get; init; } = @"C:\Windows";

    public string? LocalAppData { get; init; } = @"C:\Users\me\AppData\Local";

    public string? ProgramData { get; init; } = @"C:\ProgramData";
}
