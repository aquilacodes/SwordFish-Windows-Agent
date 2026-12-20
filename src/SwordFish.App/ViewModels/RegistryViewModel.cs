using System.Collections.ObjectModel;
using SwordFish.Core;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed class RegistryViewModel() : PageViewModel("Registry", "\uE74C")
{
    public ObservableCollection<RegistryFinding> Findings { get; } = [];

    public string Summary { get; private set; } = "Run a scan to look for registry entries left behind by removed apps.";

    public override void Load(FullScanResult result)
    {
        Findings.Clear();
        foreach (var finding in result.RegistryFindings.OrderByDescending(f => f.Severity).ThenBy(f => f.Kind))
        {
            Findings.Add(finding);
        }

        Summary = Findings.Count == 0
            ? "No stale entries found."
            : $"{Findings.Count} entries point to files or folders that no longer exist. They are listed here only; nothing has been changed.";
        OnPropertyChanged(nameof(Summary));
        Badge = Findings.Count > 0 ? Findings.Count.ToString() : null;
    }
}
