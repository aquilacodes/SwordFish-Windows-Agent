using System.Windows;
using SwordFish.App.ViewModels;
using SwordFish.Core;
using SwordFish.Core.Actions;
using SwordFish.Core.Health;
using SwordFish.Core.Platform;
using SwordFish.Core.Safety;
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

        var dataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SwordFish");
        var backupRoot = Path.Combine(dataRoot, "Backups");
        var restorePoints = new WmiRestorePointService();
        var regBackup = new RegExeBackupService();
        var executor = new SafeChangeExecutor(restorePoints, regBackup, backupRoot);
        var writer = new WindowsRegistryWriter();
        var fileOps = new PhysicalFileOperations();
        var quarantine = new Quarantine(Path.Combine(dataRoot, "Quarantine"), fileOps);

        // Junk quarantined more than RetentionPeriod ago is deleted for good.
        _ = Task.Run(() =>
        {
            try
            {
                quarantine.PurgeExpired();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Try again next launch.
            }
        });

        var services = new AppServices(
            new StartupManager(registry, writer, executor),
            new JunkCleaner(fileSystem, fileOps, quarantine),
            new RegistryCleaner(writer, executor),
            quarantine,
            new BackupHistory(backupRoot, regBackup),
            restorePoints,
            backupRoot);

        var viewModel = new MainViewModel(scanner, services);
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
        viewModel.ScanCommand.Execute(null);
    }
}
