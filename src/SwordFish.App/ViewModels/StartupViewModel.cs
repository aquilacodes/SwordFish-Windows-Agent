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

    public bool IsOn => Item.IsEnabled;

    public string OnOffText => Item.IsEnabled ? "On" : "Off";

    public bool IsBroken => Item.IsBroken;

    public bool CanToggle => Item.CanToggle;

    public string Details
    {
        get
        {
            var who = Item.Scope == StartupScope.CurrentUser ? "For you" : "For all users";
            var where = Item.Source switch
            {
                StartupSource.StartupFolder => "Startup folder",
                StartupSource.RegistryRunOnce => "registry, next sign-in only",
                _ => Item.Is32Bit ? "registry (32-bit)" : "registry",
            };
            var details = $"{who}, from the {where}";
            return Item.IsBroken ? $"{details}. Its program is missing; remove it on the Registry page." : details;
        }
    }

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
        Summary = $"{enabled} of {result.StartupItems.Count} apps start when you sign in. Turning one off works like Task Manager: the app stays installed, it just waits until you open it.";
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
