using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core;
using SwordFish.Core.Actions;
using SwordFish.Core.Models;

namespace SwordFish.App.ViewModels;

public sealed record StartupRow(StartupItem Item)
{
    public string Name => Item.Name;

    public string Command => Item.Command;

    public string Status => Item.IsBroken ? "Missing program" : Item.IsEnabled ? "Enabled" : "Disabled";

    public bool IsHealthy => !Item.IsBroken;

    public bool CanToggle => Item.CanToggle;

    public string ActionText => Item.IsEnabled ? "Disable" : "Enable";

    public string Scope => Item.Scope == StartupScope.CurrentUser ? "You" : "All users";

    public string Where => Item.Source switch
    {
        StartupSource.StartupFolder => "Startup folder",
        StartupSource.RegistryRunOnce => Item.Is32Bit ? "Registry · RunOnce (32-bit)" : "Registry · RunOnce",
        _ => Item.Is32Bit ? "Registry · Run (32-bit)" : "Registry · Run",
    };

    public string Location => Item.Location;
}

public sealed partial class StartupViewModel(StartupManager manager, Func<Task> rescan) : PageViewModel("Startup apps", "\uE7B5")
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
        Summary = $"{enabled} of {result.StartupItems.Count} apps start when you sign in. Disabling an app works like Task Manager: it stays installed and you can turn it back on here."
                  + (broken > 0 ? $" {broken} point to programs that no longer exist; remove those on the Registry page." : "");
        OnPropertyChanged(nameof(Summary));
        Badge = enabled.ToString();
    }

    [RelayCommand]
    private async Task ToggleAsync(StartupRow? row)
    {
        if (row is null || !row.CanToggle)
        {
            return;
        }

        var enable = !row.Item.IsEnabled;
        try
        {
            var outcome = await manager.SetEnabledAsync(row.Item, enable);
            if (outcome.Applied)
            {
                Report($"{row.Name} will {(enable ? "now" : "no longer")} start when you sign in. Undo it any time from Safety.");
                await rescan();
            }
            else
            {
                Report($"{row.Name} was not changed. {outcome.Error}", isError: true);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException)
        {
            Report($"{row.Name} is set for all users, so changing it needs administrator rights. Use Safety > Restart as administrator.", isError: true);
        }
    }
}
