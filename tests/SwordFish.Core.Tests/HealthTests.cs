using SwordFish.Core.Abstractions;
using SwordFish.Core.Health;
using SwordFish.Core.Tests.Fakes;

namespace SwordFish.Core.Tests;

public class HealthTests
{
    private const long GiB = 1024L * 1024 * 1024;

    private static HealthInputs Healthy() => new()
    {
        Drives = [new DriveSnapshot(@"C:\", "OS", "NTFS", 500 * GiB, 300 * GiB)],
        Memory = new MemorySnapshot(16 * GiB, 10 * GiB),
        Uptime = TimeSpan.FromHours(5),
        EnabledStartupItems = 4,
    };

    [Fact]
    public void HealthyMachineScores100()
    {
        var report = HealthScorer.Score(Healthy());

        Assert.Equal(100, report.Score);
        Assert.Equal("Excellent", report.Grade);
        Assert.All(report.Factors, f => Assert.Equal(HealthImpact.Good, f.Impact));
    }

    [Fact]
    public void EveryDeductionIsExplained()
    {
        var report = HealthScorer.Score(Healthy() with
        {
            Drives = [new DriveSnapshot(@"C:\", "OS", "NTFS", 500 * GiB, 25 * GiB)],
            Memory = new MemorySnapshot(16 * GiB, 1 * GiB),
            Uptime = TimeSpan.FromDays(12),
            EnabledStartupItems = 20,
            BrokenStartupItems = 2,
            ReclaimableJunkBytes = 8 * GiB,
            RegistryFindings = 60,
            PendingRebootReasons = ["Windows Update needs a restart to finish installing."],
        });

        Assert.Equal(100 - report.Factors.Sum(f => f.Penalty), report.Score);
        Assert.Equal(100 - (25 + 15 + 10 + 3 + 10 + 5 + 5 + 5), report.Score);
        Assert.Equal("Needs attention", report.Grade);
        Assert.All(report.Factors.Where(f => f.Penalty >= 10), f => Assert.False(string.IsNullOrEmpty(f.Advice)));
    }

    [Fact]
    public void ScoreNeverGoesBelowZero()
    {
        var full = new DriveSnapshot("X", "", "NTFS", 100, 1);
        var report = HealthScorer.Score(Healthy() with { Drives = [full, full, full, full, full] });

        Assert.Equal(0, report.Score);
    }

    [Theory]
    [InlineData(95, "Excellent")]
    [InlineData(80, "Good")]
    [InlineData(60, "Fair")]
    [InlineData(10, "Needs attention")]
    public void Grades(int score, string grade) => Assert.Equal(grade, HealthScorer.GradeFor(score));

    [Fact]
    public void DetectsPendingReboot()
    {
        var registry = new FakeRegistry()
            .Key(Hive.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")
            .Set(Hive.LocalMachine, @"System\CurrentControlSet\Control\Session Manager", "PendingFileRenameOperations", new[] { @"\??\C:\a", "" });

        Assert.Equal(2, new PendingRebootDetector(registry).GetReasons().Count);
        Assert.Empty(new PendingRebootDetector(new FakeRegistry()).GetReasons());
    }
}
