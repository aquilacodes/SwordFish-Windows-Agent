using System.Collections.ObjectModel;
using SwordFish.Core;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed record StartupRow(StartupItem Item)
{
    public string Name => Item.Name;

    public string Command => Item.Command;

    public string Status => Item.IsBroken ? "Missing program" : Item.IsEnabled ? "Enabled" : "Disabled";

    public bool IsHealthy => !Item.IsBroken;

    public string Scope => Item.Scope == StartupScope.CurrentUser ? "You" : "All users";

    public string Where => Item.Source switch
    {
        StartupSource.StartupFolder => "Startup folder",
        StartupSource.RegistryRunOnce => Item.Is32Bit ? "Registry · RunOnce (32-bit)" : "Registry · RunOnce",
        _ => Item.Is32Bit ? "Registry · Run (32-bit)" : "Registry · Run",
    };

    public string Location => Item.Location;
}

public sealed class StartupViewModel() : PageViewModel("Startup apps", "\uE7B5")
{
    public ObservableCollection<StartupRow> Items { get; } = [];

    public string Summary { get; private set; } = "Run a scan to list the apps that start with Windows.";

    public override void Load(FullScanResult result)
    {
        Items.Clear();
        foreach (var item in result.StartupItems.OrderBy(i => i.IsBroken ? 0 : 1).ThenBy(i => i.IsEnabled ? 0 : 1).ThenBy(i => i.Name))
        {
            Items.Add(new StartupRow(item));
        }

        var enabled = result.StartupItems.Count(i => i.IsEnabled);
        var broken = result.StartupItems.Count(i => i.IsBroken);
        Summary = $"{enabled} of {result.StartupItems.Count} apps start when you sign in."
                  + (broken > 0 ? $" {broken} point to programs that no longer exist." : "");
        OnPropertyChanged(nameof(Summary));
        Badge = enabled.ToString();
    }
}
