using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed partial class FindingRow(RegistryFinding finding) : ObservableObject
{
    public RegistryFinding Finding { get; } = finding;

    public FindingSeverity Severity => Finding.Severity;

    public string Title => Finding.Title;

    public string Detail => Finding.Detail;

    public string FullKeyPath => Finding.FullKeyPath;

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;
}

public sealed partial class RegistryViewModel(RegistryCleaner cleaner, Func<Task> rescan) : PageViewModel("Registry", "\uE74C")
{
    public ObservableCollection<FindingRow> Findings { get; } = [];

    public string Summary { get; private set; } = "Run a scan to look for registry entries left behind by removed apps.";

    public bool NeedsElevation => !AppServices.IsElevated;

    public override void Load(FullScanResult result)
    {
        Findings.Clear();
        foreach (var finding in result.RegistryFindings.OrderByDescending(f => f.Severity).ThenBy(f => f.Kind))
        {
            Findings.Add(new FindingRow(finding));
        }

        Summary = Findings.Count == 0
            ? "No stale entries found."
            : $"{Findings.Count} entries point to files or folders that no longer exist. Before removing any, SwordFish creates a restore point and saves a .reg backup of each key.";
        OnPropertyChanged(nameof(Summary));
        Badge = Findings.Count > 0 ? Findings.Count.ToString() : null;
    }

    [RelayCommand]
    private void SelectAll(bool select)
    {
        foreach (var row in Findings)
        {
            row.IsSelected = select;
        }
    }

    [RelayCommand]
    private async Task RemoveAsync()
    {
        var selected = Findings.Where(f => f.IsSelected).Select(f => f.Finding).ToList();
        if (selected.Count == 0)
        {
            Report("Select at least one entry to remove.", isError: true);
            return;
        }

        if (!AppServices.Confirm("Remove registry leftovers",
                $"Remove {selected.Count} registry {(selected.Count == 1 ? "entry" : "entries")}?\n\n"
                + "SwordFish will first create a System Restore point and save a .reg backup of every key. "
                + "If either fails, nothing is removed. You can undo this from the Safety page."))
        {
            return;
        }

        Report("Creating a restore point… this can take a minute.");
        var result = await cleaner.RemoveAsync(selected);
        if (!result.Outcome.Applied)
        {
            Report($"Nothing was removed. {result.Outcome.Error}", isError: true);
            return;
        }

        Report($"Removed {result.Removed} of {selected.Count} entries. Backup saved; undo it from Safety."
               + (result.Failures.Count > 0 ? $" Could not remove: {string.Join("; ", result.Failures)}" : ""),
               isError: result.Failures.Count > 0);
        await rescan();
    }
}
