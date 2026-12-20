using System.Collections.ObjectModel;
using SwordFish.App.Converters;
using SwordFish.Core;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed class CleanupViewModel() : PageViewModel("Junk files", "\uE74D")
{
    public ObservableCollection<JunkCategory> Categories { get; } = [];

    public string Summary { get; private set; } = "Run a scan to measure temporary files and caches.";

    public override void Load(FullScanResult result)
    {
        Categories.Clear();
        foreach (var category in result.Junk.OrderByDescending(c => c.ReclaimableBytes))
        {
            Categories.Add(category);
        }

        var reclaimable = result.Junk.Sum(c => c.ReclaimableBytes);
        Summary = $"{Format.Bytes(reclaimable)} could be freed. Only files older than {Core.Scanners.JunkScanner.MinimumAge.TotalHours:0} hours are counted, "
                  + "so nothing an app is using right now is included.";
        OnPropertyChanged(nameof(Summary));
        Badge = reclaimable > 0 ? Format.Bytes(reclaimable) : null;
    }
}
