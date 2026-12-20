using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Tests;

public sealed class SafeChangeExecutorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "swordfish-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeRestorePoints _restore = new();
    private readonly FakeBackup _backup = new();

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private SafeChangeExecutor Executor => new(_restore, _backup, _root);

    private static ChangePlan Plan(bool requireRestore = true) => new()
    {
        Description = "Disable Chat at startup",
        RegistryKeys = [(Hive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run")],
        RequireRestorePoint = requireRestore,
    };

    [Fact]
    public async Task BacksUpBeforeRunningTheChange()
    {
        var order = new List<string>();
        _restore.OnCreate = () => order.Add("restore");
        _backup.OnExport = () => order.Add("backup");

        var outcome = await Executor.ExecuteAsync(Plan(), _ => { order.Add("change"); return Task.CompletedTask; });

        Assert.True(outcome.Applied);
        Assert.Equal(["restore", "backup", "change"], order);
        Assert.True(File.Exists(Path.Combine(outcome.BackupFolder, "manifest.json")));
        Assert.Single(Directory.GetFiles(outcome.BackupFolder, "*.reg"));
    }

    [Fact]
    public async Task RefusesWhenRestorePointFails()
    {
        _restore.Succeeds = false;
        var ran = false;

        var outcome = await Executor.ExecuteAsync(Plan(), _ => { ran = true; return Task.CompletedTask; });

        Assert.False(outcome.Applied);
        Assert.False(ran);
        Assert.Contains("Restore point", outcome.Error);
        Assert.Equal(0, _backup.Calls);
    }

    [Fact]
    public async Task CanProceedWithoutRestorePointWhenThePlanAllowsIt()
    {
        _restore.Succeeds = false;

        var outcome = await Executor.ExecuteAsync(Plan(requireRestore: false), _ => Task.CompletedTask);

        Assert.True(outcome.Applied);
        Assert.Equal(1, _backup.Calls);
    }

    [Fact]
    public async Task RefusesWhenRegistryBackupFails()
    {
        _backup.Succeeds = false;
        var ran = false;

        var outcome = await Executor.ExecuteAsync(Plan(), _ => { ran = true; return Task.CompletedTask; });

        Assert.False(outcome.Applied);
        Assert.False(ran);
        Assert.Contains("Backup of HKCU", outcome.Error);
        Assert.Contains("\"Applied\": false", await File.ReadAllTextAsync(Path.Combine(outcome.BackupFolder, "manifest.json")));
    }

    [Fact]
    public async Task ReportsAFailedChangeAndKeepsBackups()
    {
        var outcome = await Executor.ExecuteAsync(Plan(), _ => throw new InvalidOperationException("boom"));

        Assert.False(outcome.Applied);
        Assert.Contains("boom", outcome.Error);
        Assert.Single(Directory.GetFiles(outcome.BackupFolder, "*.reg"));
    }

    private sealed class FakeRestorePoints : IRestorePointService
    {
        public bool Succeeds { get; set; } = true;

        public Action? OnCreate { get; set; }

        public Task<SafetyStepResult> CreateAsync(string description, CancellationToken cancellationToken = default)
        {
            OnCreate?.Invoke();
            return Task.FromResult(Succeeds ? SafetyStepResult.Ok("created") : SafetyStepResult.Fail("System Protection is off"));
        }
    }

    private sealed class FakeBackup : IRegistryBackupService
    {
        public bool Succeeds { get; set; } = true;

        public int Calls { get; private set; }

        public Action? OnExport { get; set; }

        public async Task<SafetyStepResult> ExportAsync(Hive hive, string keyPath, string destinationFile, CancellationToken cancellationToken = default)
        {
            Calls++;
            OnExport?.Invoke();
            if (!Succeeds)
            {
                return SafetyStepResult.Fail("access denied");
            }

            await File.WriteAllTextAsync(destinationFile, "Windows Registry Editor Version 5.00", cancellationToken);
            return SafetyStepResult.Ok("ok", destinationFile);
        }
    }
}
