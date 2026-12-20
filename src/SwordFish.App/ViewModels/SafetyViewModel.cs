using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.Input;
using SwordFish.App.Converters;
using SwordFish.Core;
using SwordFish.Core.Actions;

namespace SwordFish.App.ViewModels;

public sealed partial class SafetyViewModel(AppServices services) : PageViewModel("Safety", "\uE83D")
{
    public string BackupRoot => services.BackupRoot;

    public bool IsElevated => AppServices.IsElevated;

    public string ElevationText => IsElevated
        ? "SwordFish is running as administrator."
        : "SwordFish is running without administrator rights. Scans work, but system folders are only partly measured, and restore points (needed to remove registry leftovers) can't be created.";

    public ObservableCollection<BackupEntry> Backups { get; } = [];

    public ObservableCollection<QuarantineBatch> QuarantineBatches { get; } = [];

    public string QuarantineSummary { get; private set; } = "";

    public override void Load(FullScanResult result) => Refresh();

    public void Refresh()
    {
        Backups.Clear();
        foreach (var entry in services.Backups.List().Where(b => b.Applied).Take(50))
        {
            Backups.Add(entry);
        }

        QuarantineBatches.Clear();
        foreach (var batch in services.Quarantine.List())
        {
            QuarantineBatches.Add(batch);
        }

        QuarantineSummary = QuarantineBatches.Count == 0
            ? "The quarantine is empty."
            : $"{Format.Bytes(QuarantineBatches.Sum(b => b.TotalBytes))} in {QuarantineBatches.Count} clean-up{(QuarantineBatches.Count == 1 ? "" : "s")}. Each is deleted for good after {Quarantine.RetentionPeriod.TotalDays:0} days.";
        OnPropertyChanged(nameof(QuarantineSummary));
    }

    [RelayCommand]
    private async Task CreateRestorePointAsync()
    {
        Report("Creating a restore point… this can take a minute.");
        var result = await services.RestorePoints.CreateAsync("SwordFish manual checkpoint");
        Report(result.Message, !result.Succeeded);
    }

    [RelayCommand]
    private async Task UndoAsync(BackupEntry? entry)
    {
        if (entry is null || !AppServices.Confirm("Undo change", $"Put the registry back the way it was before \"{entry.Description}\" ({entry.CreatedAt:g})?"))
        {
            return;
        }

        var result = await services.Backups.UndoAsync(entry);
        Report(result.Succeeded ? $"{result.Message} Run a new scan to see the result." : result.Message, !result.Succeeded);
        Refresh();
    }

    [RelayCommand]
    private void RestoreBatch(QuarantineBatch? batch)
    {
        if (batch is null)
        {
            return;
        }

        var (restored, skipped) = services.Quarantine.Restore(batch);
        Report($"Put back {restored} files." + (skipped > 0 ? $" {skipped} were skipped because a newer file is already there; they stay in quarantine." : ""));
        Refresh();
    }

    [RelayCommand]
    private void EmptyQuarantine()
    {
        if (QuarantineBatches.Count == 0)
        {
            return;
        }

        var size = Format.Bytes(QuarantineBatches.Sum(b => b.TotalBytes));
        if (!AppServices.Confirm("Empty quarantine", $"Permanently delete {size} of quarantined junk files? This can't be undone."))
        {
            return;
        }

        foreach (var batch in QuarantineBatches.ToList())
        {
            try
            {
                services.Quarantine.Delete(batch);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Report($"Some files could not be deleted: {ex.Message}", isError: true);
            }
        }

        Report($"Freed {size}.");
        Refresh();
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
            Report("Restart as administrator was cancelled.");
        }
    }
}
