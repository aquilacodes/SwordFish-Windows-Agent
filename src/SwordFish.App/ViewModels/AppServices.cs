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
    Quarantine Quarantine,
    BackupHistory Backups,
    IRestorePointService RestorePoints,
    string BackupRoot)
{
    public static bool IsElevated { get; } = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public static bool Confirm(string title, string message) =>
        MessageBox.Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;
}
