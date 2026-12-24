using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SwordFish.App.Converters;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;

namespace SwordFish.App.ViewModels;

public sealed partial class LargeFilesViewModel : FileFinderViewModel
{
    private readonly LargeFileFinder _finder;

    public LargeFilesViewModel(LargeFileFinder finder, FileRemover remover, FileGuard guard, Func<Task> rescan)
        : base("Large files", "\uE9F9", remover, guard, rescan)
    {
        _finder = finder;
        Summary = "Find the files that take up the most space. Files that belong to Windows and installed programs are left out.";
    }

    public IReadOnlyList<int> Counts { get; } = [10, LargeFileFinder.DefaultCount, 50, 100, 200];

    [ObservableProperty]
    public partial int Count { get; set; } = LargeFileFinder.DefaultCount;

    public ObservableCollection<FileRow> Results { get; } = [];

    protected override IEnumerable<FileRow> Rows => Results;

    protected override async Task FindInAsync(string folder, IProgress<string> progress, CancellationToken cancellationToken)
    {
        var result = await _finder.FindAsync(folder, Count, progress, cancellationToken);
        foreach (var file in result.Files)
        {
            Results.Add(new FileRow(file));
        }

        Summary = result.Files.Count == 0
            ? $"No files found in {folder}."
            : $"Found {Files(result.Files.Count)} using {Format.Bytes(result.Files.Sum(f => f.Length))} in total. Checked {Files(result.FilesChecked)} in {folder}.";
    }

    protected override void ClearResults() => Results.Clear();

    protected override void RemoveRows(IReadOnlySet<string> paths)
    {
        foreach (var row in Results.Where(r => paths.Contains(r.Path)).ToList())
        {
            Results.Remove(row);
        }
    }
}
