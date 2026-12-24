using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;

namespace SwordFish.App.ViewModels;

/// <summary>Everything the pages need to change the system. Each of these backs up first.</summary>
public sealed record AppServices(
    StartupManager Startup,
    JunkCleaner Junk,
    RegistryCleaner Registry,
    TuneUp TuneUp,
    Quarantine Quarantine,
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

    public static bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
