using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core;

namespace SwordFish.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly SystemScanService _scanner;
    private readonly SemaphoreSlim _scanGate = new(1, 1);

    public MainViewModel(SystemScanService scanner, AppServices services)
    {
        _scanner = scanner;
        Func<Task> rescan = () => ScanCommand.ExecuteAsync(null);
        Dashboard = new DashboardViewModel(services.TuneUp, RunScanAsync, SelectPage);
        Safety = new SafetyViewModel(services);
        Pages =
        [
            Dashboard,
            new StartupViewModel(services.Startup, rescan),
            new CleanupViewModel(services.Junk, rescan),
            new LargeFilesViewModel(services.LargeFiles, services.FileRemover, services.FileGuard, rescan),
            new DuplicateFilesViewModel(services.DuplicateFiles, services.FileRemover, services.FileGuard, rescan),
            new RegistryViewModel(services.Registry, rescan),
            Safety,
        ];
        SelectedPage = Dashboard;
    }

    public SafetyViewModel Safety { get; }

    public string Version => App.Version;

    /// <summary>Opens the page whose title starts with <paramref name="title"/> (used by --page).</summary>
    public void SelectPage(string title)
    {
        var page = Pages.FirstOrDefault(p => p.Title.StartsWith(title, StringComparison.OrdinalIgnoreCase));
        if (page is not null)
        {
            SelectedPage = page;
        }
    }

    public DashboardViewModel Dashboard { get; }

    public ObservableCollection<PageViewModel> Pages { get; }

    [ObservableProperty]
    public partial PageViewModel SelectedPage { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Starting a scan…";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    public partial bool IsScanning { get; set; }

    private bool CanScan() => !IsScanning;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private Task ScanAsync() => RunScanAsync();

    /// <summary>Scans and updates every page. One scan runs at a time, so an older result never replaces a newer one. Null if it failed.</summary>
    private async Task<FullScanResult?> RunScanAsync()
    {
        await _scanGate.WaitAsync();
        IsScanning = true;
        try
        {
            var progress = new Progress<string>(message => Status = message);
            var result = await _scanner.ScanAsync(progress);
            foreach (var page in Pages)
            {
                page.Load(result);
            }

            Status = $"Scanned at {result.CompletedAt:t}. Scans only read; nothing was changed.";
            return result;
        }
        catch (Exception ex)
        {
            Status = $"Scan failed: {ex.Message}";
            return null;
        }
        finally
        {
            IsScanning = false;
            _scanGate.Release();
        }
    }
}
