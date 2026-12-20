using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.App.Converters;
using SwordFish.Core;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed partial class JunkRow(JunkCategory category) : ObservableObject
{
    public JunkCategory Category { get; } = category;

    public bool CanClean => Category.ReclaimableBytes > 0;

    public bool NeedsAdminNote => Category.RequiresAdmin && !AppServices.IsElevated;

    public string FilesText => Category.ReclaimableFileCount switch
    {
        0 => "Nothing to clean",
        1 => "1 file",
        var n => $"{n:N0} files",
    };

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = category.ReclaimableBytes > 0;
}

public sealed partial class CleanupViewModel(JunkCleaner cleaner, Func<Task> rescan) : PageViewModel("Junk files", "\uE74D")
{
    public ObservableCollection<JunkRow> Categories { get; } = [];

    public string Summary { get; private set; } = "Run a scan to measure temporary files and caches.";

    public override void Load(FullScanResult result)
    {
        Categories.Clear();
        foreach (var category in result.Junk.OrderByDescending(c => c.ReclaimableBytes))
        {
            Categories.Add(new JunkRow(category));
        }

        var reclaimable = result.Junk.Sum(c => c.ReclaimableBytes);
        Summary = $"{Format.Bytes(reclaimable)} can be freed. Only files older than {Core.Scanners.JunkScanner.MinimumAge.TotalHours:0} hours count, "
                  + $"and cleaned files wait in a quarantine for {Quarantine.RetentionPeriod.TotalDays:0} days, so you can put them back.";
        OnPropertyChanged(nameof(Summary));
        Badge = reclaimable > 0 ? Format.Bytes(reclaimable) : null;
    }

    [RelayCommand]
    private async Task CleanAsync()
    {
        var selected = Categories.Where(r => r.IsSelected && r.CanClean).Select(r => r.Category).ToList();
        if (selected.Count == 0)
        {
            Report("Select at least one category with something to clean.", isError: true);
            return;
        }

        var size = Format.Bytes(selected.Sum(c => c.ReclaimableBytes));
        if (!AppServices.Confirm("Clean junk files", $"Move about {size} of junk files to SwordFish's quarantine?\n\n"
                + $"They stay there for {Quarantine.RetentionPeriod.TotalDays:0} days and can be put back from the Safety page. Files that are in use are skipped."))
        {
            return;
        }

        var result = await cleaner.CleanAsync(selected);
        Report(result.MovedFiles == 0
            ? "Nothing was moved. The files may be in use, or need administrator rights."
            : $"Moved {Format.Bytes(result.MovedBytes)} ({result.MovedFiles} files) to quarantine."
              + (result.SkippedFiles > 0 ? $" Skipped {result.SkippedFiles} files that were in use or protected." : "")
              + " To free the space now, empty the quarantine on the Safety page.");
        await rescan();
    }
}
