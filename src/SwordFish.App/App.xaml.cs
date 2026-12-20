using System.Reflection;
using System.Windows;
using System.Windows.Threading;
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
    public static string DataRoot { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SwordFish");

    public static string Version { get; } =
        typeof(App).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "dev";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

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

        var dataRoot = DataRoot;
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

    /// <summary>Writes crash details to %LOCALAPPDATA%\SwordFish\crash.log so beta testers can send them in.</summary>
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var log = Path.Combine(DataRoot, "crash.log");
        try
        {
            Directory.CreateDirectory(DataRoot);
            File.AppendAllText(log, $"[{DateTimeOffset.Now:O}] SwordFish {Version}{Environment.NewLine}{e.Exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }

        MessageBox.Show(
            $"Something went wrong: {e.Exception.Message}\n\nNo change was left half-done: every change is backed up before it runs. Details were saved to {log}.",
            "SwordFish", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
