using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SwordFish.App.Converters;
using SwordFish.Core;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Health;

namespace SwordFish.App.ViewModels;

public sealed record DriveRow(string Name, string Detail, double UsedPercent, bool IsLow);

public sealed partial class DashboardViewModel() : PageViewModel("Health", "\uE95E")
{
    [ObservableProperty]
    public partial bool HasResult { get; set; }

    [ObservableProperty]
    public partial int Score { get; set; }

    [ObservableProperty]
    public partial string Grade { get; set; } = "Checking this PC";

    [ObservableProperty]
    public partial string Headline { get; set; } = "The first scan takes a few seconds. Scanning only reads; it changes nothing.";

    [ObservableProperty]
    public partial string OsLine { get; set; } = "";

    [ObservableProperty]
    public partial string MachineLine { get; set; } = "";

    [ObservableProperty]
    public partial string MemoryLine { get; set; } = "";

    [ObservableProperty]
    public partial double MemoryPercent { get; set; }

    [ObservableProperty]
    public partial string UptimeLine { get; set; } = "";

    [ObservableProperty]
    public partial string StartupValue { get; set; } = "";

    [ObservableProperty]
    public partial string StartupLine { get; set; } = "";

    [ObservableProperty]
    public partial string JunkLine { get; set; } = "";

    public ObservableCollection<HealthFactor> Factors { get; } = [];

    public ObservableCollection<DriveRow> Drives { get; } = [];

    public override void Load(FullScanResult result)
    {
        HasResult = true;
        Score = result.Health.Score;
        Grade = result.Health.Grade;
        var issues = result.Health.Factors.Count(f => f.Penalty > 0);
        Headline = issues == 0
            ? "Nothing needs your attention."
            : $"{issues} {(issues == 1 ? "thing" : "things")} could make this PC run better. They're listed below, biggest first.";

        var os = result.OperatingSystem;
        OsLine = $"{os.ProductName} {os.DisplayVersion}, build {os.Build}".Replace("  ", " ");
        MachineLine = $"{os.MachineName}, {os.ProcessorCount} logical processors";
        MemoryLine = $"{Format.Bytes(result.Memory.TotalBytes - result.Memory.AvailableBytes)} of {Format.Bytes(result.Memory.TotalBytes)}";
        MemoryPercent = result.Memory.LoadFraction * 100;
        UptimeLine = Format.Duration(result.Uptime);
        StartupValue = result.StartupItems.Count(s => s.IsEnabled).ToString();
        StartupLine = $"of {result.StartupItems.Count} start at sign-in";
        JunkLine = Format.Bytes(result.Junk.Sum(j => j.ReclaimableBytes));

        Factors.Clear();
        foreach (var factor in result.Health.Factors.OrderByDescending(f => f.Penalty))
        {
            Factors.Add(factor);
        }

        Drives.Clear();
        foreach (DriveSnapshot d in result.Drives)
        {
            var label = string.IsNullOrWhiteSpace(d.Label) ? "Local Disk" : d.Label;
            Drives.Add(new DriveRow(
                $"{label} ({d.Name.TrimEnd('\\')})",
                $"{Format.Bytes(d.FreeBytes)} free of {Format.Bytes(d.TotalBytes)}",
                (1 - d.FreeFraction) * 100,
                d.FreeFraction < 0.10));
        }
    }
}
