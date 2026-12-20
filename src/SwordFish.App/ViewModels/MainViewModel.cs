using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core;

namespace SwordFish.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SystemScanService _scanner;

    public MainViewModel(SystemScanService scanner, AppServices services)
    {
        _scanner = scanner;
        Func<Task> rescan = () => ScanCommand.ExecuteAsync(null);
        Dashboard = new DashboardViewModel();
        Safety = new SafetyViewModel(services);
        Pages =
        [
            Dashboard,
            new StartupViewModel(services.Startup, rescan),
            new CleanupViewModel(services.Junk, rescan),
            new RegistryViewModel(services.Registry, rescan),
            Safety,
        ];
        SelectedPage = Dashboard;
    }

    public SafetyViewModel Safety { get; }

    public string Version => App.Version;

    public DashboardViewModel Dashboard { get; }

    public ObservableCollection<PageViewModel> Pages { get; }

    [ObservableProperty]
    public partial PageViewModel SelectedPage { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Ready";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    public partial bool IsScanning { get; set; }

    private bool CanScan() => !IsScanning;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanAsync()
    {
        IsScanning = true;
        try
        {
            var progress = new Progress<string>(message => Status = message);
            var result = await _scanner.ScanAsync(progress);
            foreach (var page in Pages)
            {
                page.Load(result);
            }

            Status = $"Scan finished in {result.Duration.TotalSeconds:0.0}s · nothing was changed";
        }
        catch (Exception ex)
        {
            Status = $"Scan failed: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
        }
    }
}
