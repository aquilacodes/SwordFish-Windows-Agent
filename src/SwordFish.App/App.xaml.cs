using System.Windows;
using SwordFish.App.ViewModels;
using SwordFish.Core;
using SwordFish.Core.Health;
using SwordFish.Core.Platform;
using SwordFish.Core.Scanners;

namespace SwordFish.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var registry = new WindowsRegistryReader();
        var fileSystem = new PhysicalFileSystem();
        var folders = new WindowsKnownFolders();
        var startup = new StartupScanner(registry, fileSystem, folders);
        var scanner = new SystemScanService(
            new WindowsSystemInfo(registry),
            startup,
            new JunkScanner(fileSystem, folders),
            new RegistryScanner(registry, fileSystem, startup),
            new PendingRebootDetector(registry));

        var backupRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SwordFish", "Backups");
        var safety = new SafetyViewModel(new WmiRestorePointService(), backupRoot);

        var viewModel = new MainViewModel(scanner, safety);
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
        viewModel.ScanCommand.Execute(null);
    }
}
