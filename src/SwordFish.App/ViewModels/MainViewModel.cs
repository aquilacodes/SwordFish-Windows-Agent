using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core;

namespace SwordFish.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SystemScanService _scanner;

    public MainViewModel(SystemScanService scanner, SafetyViewModel safety)
    {
        _scanner = scanner;
        Dashboard = new DashboardViewModel();
        Pages = [Dashboard, new StartupViewModel(), new CleanupViewModel(), new RegistryViewModel(), safety];
        SelectedPage = Dashboard;
    }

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
