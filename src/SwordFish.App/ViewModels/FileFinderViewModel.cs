using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SwordFish.App.Converters;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;

namespace SwordFish.App.ViewModels;

public sealed record ScanLocation(string Name, string Path)
{
    public override string ToString() => Name;
}

/// <summary>A choice in a drop-down.</summary>
public sealed record Choice<T>(string Name, T Value)
{
    public override string ToString() => Name;
}

/// <param name="copies">For a duplicate, every file in its group.</param>
public sealed partial class FileRow(FileEntry file, IReadOnlyList<FileEntry>? copies = null) : ObservableObject
{
    private static readonly string[] OneDriveFolders =
        new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }.Select(Environment.GetEnvironmentVariable).OfType<string>().Where(f => f.Length > 0).Distinct().ToArray();

    public FileRemoval Removal { get; } = new(file, copies);

    public string Path => file.Path;

    public string Name => System.IO.Path.GetFileName(file.Path);

    public string? Folder => System.IO.Path.GetDirectoryName(file.Path);

    public long Length => file.Length;

    public string ModifiedText => $"Changed {file.LastWriteTimeUtc.ToLocalTime():d}";

    /// <summary>Something to know before deleting this file, or null.</summary>
    public string? Caution { get; } =
        FileGuard.IsAppData(file.Path) ? "An app stores its data here. Deleting this file could reset or break that app."
        : OneDriveFolders.Any(f => FileGuard.IsSameOrUnder(file.Path, f)) ? "In OneDrive, so deleting it here also deletes it from the cloud and your other devices."
        : null;

    /// <summary>The copy SwordFish would keep.</summary>
    public bool IsSuggestedKeeper => copies is not null && copies[0] == file;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private void ShowInFolder() => Process.Start("explorer.exe", $"/select,\"{file.Path}\"")?.Dispose();
}

/// <summary>What the large file and duplicate file pages share: where to look, finding, and deleting the ticked files.</summary>
public abstract partial class FileFinderViewModel : PageViewModel
{
    private readonly FileRemover _remover;
    private readonly FileGuard _guard;
    private readonly Func<Task> _rescan;

    protected FileFinderViewModel(string title, string glyph, FileRemover remover, FileGuard guard, Func<Task> rescan)
        : base(title, glyph)
    {
        (_remover, _guard, _rescan) = (remover, guard, rescan);
        Locations = new(DefaultLocations());
        Location = Locations.FirstOrDefault();
    }

    public ObservableCollection<ScanLocation> Locations { get; }

    [ObservableProperty]
    public partial ScanLocation? Location { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = "";

    /// <summary>What is happening right now, while finding or deleting.</summary>
    [ObservableProperty]
    public partial string? Activity { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleCommand), nameof(DeletePermanentlyCommand), nameof(FindCommand))]
    public partial bool IsDeleting { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecycleCommand), nameof(DeletePermanentlyCommand))]
    public partial string? SelectionText { get; set; }

    [ObservableProperty]
    public partial bool HasResults { get; set; }

    protected abstract IEnumerable<FileRow> Rows { get; }

    /// <summary>Looks through <paramref name="folder"/>, fills the page and returns once done.</summary>
    protected abstract Task FindInAsync(string folder, IProgress<string> progress, CancellationToken cancellationToken);

    protected abstract void ClearResults();

    protected abstract void RemoveRows(IReadOnlySet<string> paths);

    /// <summary>Picks a folder without asking (used by --find).</summary>
    public void UseFolder(string folder)
    {
        var location = Locations.FirstOrDefault(l => l.Path.Equals(folder, StringComparison.OrdinalIgnoreCase));
        if (location is null)
        {
            Locations.Add(location = new ScanLocation(folder, folder));
        }

        Location = location;
    }

    [RelayCommand]
    private void ChooseFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose a folder to look in", InitialDirectory = Location?.Path };
        if (dialog.ShowDialog() == true)
        {
            UseFolder(dialog.FolderName);
        }
    }

    private bool CanFind() => !IsDeleting;

    [RelayCommand(IncludeCancelCommand = true, CanExecute = nameof(CanFind))]
    private async Task FindAsync(CancellationToken cancellationToken)
    {
        if (Location is not { } location)
        {
            return;
        }

        if (_guard.IsProtected(location.Path))
        {
            Report("That folder belongs to Windows or installed programs, so SwordFish won't list its files. Uninstall programs from Windows Settings instead.", isError: true);
            return;
        }

        if (!Directory.Exists(location.Path))
        {
            Report($"{location.Path} isn't available.", isError: true);
            return;
        }

        Message = null;
        ClearResults();
        UpdateSelection();
        HasResults = false;
        Activity = "Looking for files…";
        try
        {
            await FindInAsync(location.Path, ActivityProgress(), cancellationToken);
            Track(Rows);
            HasResults = Rows.Any();
        }
        catch (OperationCanceledException)
        {
            Report("Stopped. Nothing was changed.");
        }
        finally
        {
            Activity = null;
        }
    }

    private bool CanDelete() => SelectionText is not null && !IsDeleting;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task RecycleAsync() => DeleteAsync(RemovalMode.RecycleBin);

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task DeletePermanentlyAsync() => DeleteAsync(RemovalMode.Permanent);

    private async Task DeleteAsync(RemovalMode mode)
    {
        var selected = Rows.Where(r => r.IsSelected).ToList();
        if (selected.Count == 0 || !Confirm(selected, mode))
        {
            return;
        }

        IsDeleting = true;
        FileRemovalResult result;
        try
        {
            result = await _remover.RemoveAsync(selected.Select(r => r.Removal).ToList(), mode, ActivityProgress());
        }
        finally
        {
            IsDeleting = false;
            Activity = null;
        }

        RemoveRows(result.Removed.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase));
        HasResults = Rows.Any();
        UpdateSelection();

        var done = $"{Files(result.Removed.Count)} ({Format.Bytes(result.RemovedBytes)})";
        var text = result.Removed.Count == 0 ? "Nothing was deleted."
            : mode == RemovalMode.Permanent ? $"Permanently deleted {done}."
            : result.NotRecycled > 0 ? $"Deleted {done}. {Files(result.NotRecycled)} didn't fit in the Recycle Bin and can't be restored."
            : $"Moved {done} to the Recycle Bin. The space is freed when you empty it.";
        if (result.Failures.Count > 0)
        {
            text += $" Kept {Files(result.Failures.Count)}: "
                    + string.Join("; ", result.Failures.Take(3).Select(f => $"{Path.GetFileName(f.Path)} ({f.Reason})"))
                    + (result.Failures.Count > 3 ? $"; and {result.Failures.Count - 3} more." : ".");
        }

        Report(text, isError: result.Failures.Count > 0);
        if (mode == RemovalMode.Permanent && result.Removed.Count > 0)
        {
            await _rescan(); // free space affects the health score
        }
    }

    private static bool Confirm(List<FileRow> selected, RemovalMode mode)
    {
        var what = $"{Files(selected.Count)} ({Format.Bytes(selected.Sum(r => r.Length))})";
        var list = string.Join("\n", selected.Take(8).Select(r => r.Path)) + (selected.Count > 8 ? $"\n…and {selected.Count - 8} more" : "");
        var cautions = string.Concat(selected.Select(r => r.Caution).OfType<string>().Distinct().Select(c => $"\n\nBe careful: {c}"));
        return mode == RemovalMode.Permanent
            ? AppServices.Confirm("Delete permanently", $"Permanently delete {what}?\n\n{list}{cautions}\n\nThis can't be undone, not even from the Recycle Bin or the Safety page.", warning: true)
            : AppServices.Confirm("Move to Recycle Bin", $"Move {what} to the Recycle Bin?\n\n{list}{cautions}\n\nUntil the Recycle Bin is emptied, you can restore from there. A file that doesn't fit there is kept.");
    }

    /// <summary>Progress messages can arrive just after the work ends, so late ones are dropped.</summary>
    private Progress<string> ActivityProgress() => new(message =>
    {
        if (IsDeleting || FindCommand.IsRunning)
        {
            Activity = message;
        }
    });

    protected void Track(IEnumerable<FileRow> rows)
    {
        foreach (var row in rows)
        {
            row.PropertyChanged += OnRowChanged;
        }
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileRow.IsSelected))
        {
            UpdateSelection();
        }
    }

    private void UpdateSelection()
    {
        var selected = Rows.Where(r => r.IsSelected).ToList();
        SelectionText = selected.Count == 0 ? null : $"{Files(selected.Count)} selected, {Format.Bytes(selected.Sum(r => r.Length))}";
    }

    protected static string Files(int count) => count == 1 ? "1 file" : $"{count:N0} files";

    private static IEnumerable<ScanLocation> DefaultLocations()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length > 0)
        {
            yield return new ScanLocation("Your files", profile);
        }

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType is DriveType.Fixed or DriveType.Removable && drive.IsReady)
            {
                yield return new ScanLocation($"Drive {drive.Name.TrimEnd('\\')}", drive.Name);
            }
        }
    }
}
