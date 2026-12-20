using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Tests.Fakes;

public sealed class FakeRestorePoints : IRestorePointService
{
    public bool Succeeds { get; set; } = true;

    public int Calls { get; private set; }

    public Action? OnCreate { get; set; }

    public Task<SafetyStepResult> CreateAsync(string description, CancellationToken cancellationToken = default)
    {
        Calls++;
        OnCreate?.Invoke();
        return Task.FromResult(Succeeds ? SafetyStepResult.Ok("created") : SafetyStepResult.Fail("System Protection is off"));
    }
}

public sealed class FakeBackup : IRegistryBackupService
{
    public bool Succeeds { get; set; } = true;

    public int Calls { get; private set; }

    public List<(Hive Hive, string KeyPath)> Exported { get; } = [];

    public List<string> Imported { get; } = [];

    public Action? OnExport { get; set; }

    public async Task<SafetyStepResult> ExportAsync(Hive hive, string keyPath, string destinationFile, CancellationToken cancellationToken = default)
    {
        Calls++;
        OnExport?.Invoke();
        if (!Succeeds)
        {
            return SafetyStepResult.Fail("access denied");
        }

        Exported.Add((hive, keyPath));
        await File.WriteAllTextAsync(destinationFile, "Windows Registry Editor Version 5.00", cancellationToken);
        return SafetyStepResult.Ok("ok", destinationFile);
    }

    public Task<SafetyStepResult> ImportAsync(string regFile, CancellationToken cancellationToken = default)
    {
        Imported.Add(Path.GetFileName(regFile));
        return Task.FromResult(SafetyStepResult.Ok("imported"));
    }
}

/// <summary>A temporary folder deleted when the test ends.</summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "swordfish-tests-" + Guid.NewGuid().ToString("N"));

    public TempFolder() => Directory.CreateDirectory(Path);

    public string Sub(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
