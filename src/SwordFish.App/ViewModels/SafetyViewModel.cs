using System.Diagnostics;
using System.Security.Principal;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.Core.Safety;

namespace SwordFish.App.ViewModels;

public sealed partial class SafetyViewModel(IRestorePointService restorePoints, string backupRoot) : PageViewModel("Safety", "\uE83D")
{
    public string BackupRoot { get; } = backupRoot;

    public bool IsElevated { get; } = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

    public string ElevationText => IsElevated
        ? "SwordFish is running as administrator."
        : "SwordFish is running without administrator rights. Scans work, but system folders are measured only partly and restore points can't be created.";

    [ObservableProperty]
    public partial string? RestoreStatus { get; set; }

    [RelayCommand]
    private async Task CreateRestorePointAsync()
    {
        RestoreStatus = "Creating a restore point… this can take a minute.";
        var result = await restorePoints.CreateAsync("SwordFish manual checkpoint");
        RestoreStatus = result.Message;
    }

    [RelayCommand]
    private void OpenBackups()
    {
        Directory.CreateDirectory(BackupRoot);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{BackupRoot}\"") { UseShellExecute = true });
    }

    [RelayCommand]
    private void RestartAsAdmin()
    {
        var exe = Environment.ProcessPath;
        if (exe is null)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            System.Windows.Application.Current.Shutdown();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            RestoreStatus = "Restart as administrator was cancelled.";
        }
    }
}
