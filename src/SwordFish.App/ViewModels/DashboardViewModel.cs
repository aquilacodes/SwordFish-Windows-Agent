using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.App.Converters;
using SwordFish.Core;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Health;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed record DriveRow(string Name, string Detail, double UsedPercent, bool IsLow);

/// <summary>One fix offered by the tune-up, with a tick box.</summary>
public sealed partial class TuneUpRow(string title, string detail, bool canRun) : ObservableObject
{
    public string Title { get; } = title;

    public string Detail { get; } = detail;

    public bool CanRun { get; } = canRun;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = canRun;
}

public sealed partial class DashboardViewModel(TuneUp tuneUp, Func<Task<FullScanResult?>> rescan, Action<string> openPage)
    : PageViewModel("Health", "\uE95E")
{
    /// <summary>Command line switch that opens the tune-up choices once the first scan is done.</summary>
    public const string TuneUpArgument = "--tune-up";

    private IReadOnlyList<JunkCategory> _junk = [];
    private IReadOnlyList<RegistryFinding> _findings = [];
    private TuneUpRow? _junkRow;
    private TuneUpRow? _registryRow;

    public bool ReviewAfterScan { get; set; }

    public ObservableCollection<TuneUpRow> Fixes { get; } = [];

    /// <summary>True while the tune-up choices are open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOfferTuneUp))]
    public partial bool IsReviewing { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanOfferTuneUp))]
    public partial bool IsTuningUp { get; set; }

    [ObservableProperty]
    public partial string TuneUpProgress { get; set; } = "";

    /// <summary>Set when many apps start at sign-in. Only a suggestion: which ones to turn off is a personal choice.</summary>
    [ObservableProperty]
    public partial string? StartupSuggestion { get; set; }

    [ObservableProperty]
    public partial bool NeedsAdmin { get; set; }

    public bool CanOfferTuneUp => !IsReviewing && !IsTuningUp && (Fixes.Count > 0 || StartupSuggestion is not null);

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
        LoadTuneUp(result);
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

    private void LoadTuneUp(FullScanResult result)
    {
        // System folders can't be cleaned without administrator rights, so they aren't promised.
        _junk = result.Junk.Where(c => c.ReclaimableBytes > 0 && (AppServices.IsElevated || !c.RequiresAdmin)).ToList();
        _findings = result.RegistryFindings;
        _junkRow = _junk.Count == 0 ? null : new TuneUpRow(
            $"Clean {Format.Bytes(_junk.Sum(c => c.ReclaimableBytes))} of junk files",
            $"{string.Join(", ", _junk.Select(c => c.Name))}. They wait in quarantine for {Quarantine.RetentionPeriod.TotalDays:0} days, so you can put them back.",
            canRun: true);
        _registryRow = _findings.Count == 0 ? null : new TuneUpRow(
            $"Remove {_findings.Count} registry {(_findings.Count == 1 ? "leftover" : "leftovers")}",
            AppServices.IsElevated
                ? "A restore point and a backup of every key are made first. If either fails, nothing is removed."
                : "Needs administrator rights, to create a restore point first.",
            canRun: AppServices.IsElevated);

        Fixes.Clear();
        foreach (var row in new[] { _junkRow, _registryRow }.OfType<TuneUpRow>())
        {
            Fixes.Add(row);
        }

        NeedsAdmin = !AppServices.IsElevated && (_findings.Count > 0 || result.Junk.Any(c => c.RequiresAdmin && c.ReclaimableBytes > 0));
        StartupSuggestion = result.Health.Factors.FirstOrDefault(f => f.Area == "Startup" && f.Penalty >= 5)?.Summary;

        // A new scan means new choices, so never leave old ones open.
        IsReviewing = ReviewAfterScan && !IsTuningUp;
        ReviewAfterScan = false;
        OnPropertyChanged(nameof(CanOfferTuneUp));
    }

    [RelayCommand]
    private void ReviewTuneUp()
    {
        Message = null;
        IsReviewing = true;
    }

    [RelayCommand]
    private void CancelTuneUp() => IsReviewing = false;

    [RelayCommand]
    private void ReviewStartup() => openPage("Startup");

    [RelayCommand]
    private void RestartForTuneUp()
    {
        if (!AppServices.RestartAsAdmin(TuneUpArgument))
        {
            Report("Restart as administrator was cancelled.");
        }
    }

    [RelayCommand]
    private async Task RunTuneUpAsync()
    {
        var junk = _junkRow is { IsSelected: true, CanRun: true } ? _junk : [];
        var findings = _registryRow is { IsSelected: true, CanRun: true } ? _findings : [];
        if (junk.Count == 0 && findings.Count == 0)
        {
            Report("Select at least one fix to run.", isError: true);
            return;
        }

        var before = Score;
        Message = null;
        IsReviewing = false;
        IsTuningUp = true;
        try
        {
            TuneUpProgress = "Starting…";
            var result = await tuneUp.RunAsync(junk, findings, new Progress<string>(text => TuneUpProgress = text));
            TuneUpProgress = "Checking the result…";
            var after = await rescan();
            Report(Describe(result, before, after?.Health.Score), result.HasErrors);
        }
        finally
        {
            IsTuningUp = false;
        }
    }

    private static string Describe(TuneUpResult result, int before, int? after)
    {
        var parts = new List<string>();
        if (after is not null)
        {
            parts.Add(after == before ? $"Your score is still {before}." : $"Your score went from {before} to {after}.");
        }

        if (result.Junk is { } junk)
        {
            parts.Add(junk.MovedFiles == 0
                ? "No junk files could be moved; they may be in use."
                : $"Moved {Format.Bytes(junk.MovedBytes)} of junk to quarantine. The space is freed after {Quarantine.RetentionPeriod.TotalDays:0} days, or when you empty the quarantine on the Safety page.");
        }

        if (result.JunkError is not null)
        {
            parts.Add($"Cleaning junk files stopped: {result.JunkError}");
        }

        if (result.RegistryError is not null)
        {
            parts.Add($"No registry leftovers were removed. {result.RegistryError}");
        }
        else if (result.Registry is { } registry)
        {
            parts.Add($"Removed {registry.Removed} registry {(registry.Removed == 1 ? "leftover" : "leftovers")}.");
            if (registry.Failures.Count > 0)
            {
                parts.Add($"Could not remove: {string.Join("; ", registry.Failures)}.");
            }
        }

        if (result.ChangedAnything)
        {
            parts.Add("You can undo this from Safety.");
        }

        return string.Join(" ", parts);
    }
}
