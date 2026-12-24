using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;

namespace SwordFish.App.ViewModels;

/// <summary>
/// Everything the pages need to change the system. Each of these backs up first, except <see cref="FileRemover"/>,
/// which deletes files the person picked one by one.
/// </summary>
public sealed record AppServices(
    StartupManager Startup,
    JunkCleaner Junk,
    RegistryCleaner Registry,
    TuneUp TuneUp,
    Quarantine Quarantine,
    LargeFileFinder LargeFiles,
    DuplicateFileFinder DuplicateFiles,
    FileRemover FileRemover,
    FileGuard FileGuard,
    BackupHistory Backups,
    IRestorePointService RestorePoints,
    string BackupRoot)
{
    public static bool IsElevated { get; } = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    /// <summary>Asks Windows to start SwordFish again as administrator and closes this window. False if the person said no.</summary>
    public static bool RestartAsAdmin(string arguments = "")
    {
        if (Environment.ProcessPath is not { } exe)
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = true, Verb = "runas" });
            Application.Current.Shutdown();
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    public static bool Confirm(string title, string message, bool warning = false) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, warning ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
