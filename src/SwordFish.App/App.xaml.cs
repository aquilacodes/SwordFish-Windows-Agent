using System.Reflection;
using System.Windows;
using System.Windows.Interop;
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

        var junkCleaner = new JunkCleaner(fileSystem, fileOps, quarantine);
        var registryCleaner = new RegistryCleaner(writer, executor);
        var inventory = new PhysicalFileInventory();
        var guard = new FileGuard(folders, dataRoot);
        nint mainWindowHandle = 0;
        var services = new AppServices(
            new StartupManager(registry, writer, executor),
            junkCleaner,
            registryCleaner,
            new TuneUp(junkCleaner, registryCleaner),
            quarantine,
            new LargeFileFinder(inventory, guard),
            new DuplicateFileFinder(inventory, guard),
            new FileRemover(inventory, new WindowsFileDeleter(() => mainWindowHandle), guard),
            guard,
            new BackupHistory(backupRoot, regBackup),
            restorePoints,
            backupRoot);

        var viewModel = new MainViewModel(scanner, services);
        var window = new MainWindow { DataContext = viewModel };
        ApplyDeveloperArguments(e.Args, window, viewModel);
        viewModel.Dashboard.ReviewAfterScan = e.Args.Contains(DashboardViewModel.TuneUpArgument);
        MainWindow = window;
        window.Show();
        mainWindowHandle = new WindowInteropHelper(window).Handle;
        viewModel.ScanCommand.Execute(null);
    }

    /// <summary>
    /// <c>--page Startup</c> opens a page and <c>--window x,y,width,height</c> places the window.
    /// After <c>--page Large</c> or <c>--page Duplicate</c>, <c>--find folder</c> starts looking in that folder.
    /// Used by the UI snapshot workflow to take screenshots of each page.
    /// </summary>
    private static void ApplyDeveloperArguments(string[] args, Window window, MainViewModel viewModel)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            switch (args[i])
            {
                case "--page":
                    viewModel.SelectPage(args[i + 1]);
                    break;
                case "--find" when viewModel.SelectedPage is FileFinderViewModel finder:
                    finder.UseFolder(args[i + 1]);
                    finder.FindCommand.Execute(null);
                    break;
                case "--window":
                    var parts = args[i + 1].Split(',').Select(p => double.TryParse(p, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : double.NaN).ToArray();
                    if (parts.Length == 4 && parts.All(double.IsFinite))
                    {
                        window.WindowStartupLocation = WindowStartupLocation.Manual;
                        (window.Left, window.Top, window.Width, window.Height) = (parts[0], parts[1], parts[2], parts[3]);
                    }

                    break;
            }
        }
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
            $"Something went wrong: {e.Exception.Message}\n\nClean-ups and registry changes are backed up before they run, so you can undo them from the Safety page. Details were saved to {log}.",
            "SwordFish", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
