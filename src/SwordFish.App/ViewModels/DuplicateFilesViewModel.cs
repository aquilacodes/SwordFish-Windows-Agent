using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SwordFish.App.Converters;
using SwordFish.Core.Actions;
using SwordFish.Core.Safety;
using SwordFish.Core.Scanners;

namespace SwordFish.App.ViewModels;

public sealed class DuplicateGroupRow(DuplicateGroup group)
{
    public ObservableCollection<FileRow> Copies { get; } = new(group.Copies.Select(c => new FileRow(c, group.Copies)));

    public string Title => $"{Copies.Count:N0} identical files, {Format.Bytes(group.Length)} each";
}

public sealed partial class DuplicateFilesViewModel : FileFinderViewModel
{
    /// <summary>Enough to act on without slowing the page down. The groups that waste the most come first.</summary>
    private const int MaxRows = 500;

    private readonly DuplicateFileFinder _finder;

    public DuplicateFilesViewModel(DuplicateFileFinder finder, FileRemover remover, FileGuard guard, Func<Task> rescan)
        : base("Duplicate files", "\uE8C8", remover, guard, rescan)
    {
        _finder = finder;
        MinimumSize = MinimumSizes[1];
        Summary = "Find files with exactly the same content, whatever they are called. App data and files that belong to Windows or installed programs are left out.";
    }

    public IReadOnlyList<Choice<long>> MinimumSizes { get; } =
    [
        new("Any size", 0),
        new("1 MB or larger", DuplicateFileFinder.DefaultMinimumBytes),
        new("10 MB or larger", 10L * 1024 * 1024),
        new("100 MB or larger", 100L * 1024 * 1024),
    ];

    [ObservableProperty]
    public partial Choice<long> MinimumSize { get; set; }

    public ObservableCollection<DuplicateGroupRow> Groups { get; } = [];

    protected override IEnumerable<FileRow> Rows => Groups.SelectMany(g => g.Copies);

    protected override async Task FindInAsync(string folder, IProgress<string> progress, CancellationToken cancellationToken)
    {
        var result = await _finder.FindAsync(folder, MinimumSize.Value, progress, cancellationToken);
        var rows = 0;
        foreach (var group in result.Groups)
        {
            if (rows > 0 && rows + group.Copies.Count > MaxRows)
            {
                break;
            }

            Groups.Add(new DuplicateGroupRow(group));
            rows += group.Copies.Count;
        }

        Summary = result.Groups.Count == 0
            ? $"No duplicates found. Checked {Files(result.FilesChecked)} in {folder}."
            : $"Found {Format.Bytes(result.WastedBytes)} of extra copies. Checked {Files(result.FilesChecked)} in {folder}."
              + (Groups.Count < result.Groups.Count ? $" Showing the {Groups.Count:N0} of {result.Groups.Count:N0} groups that waste the most." : "");
    }

    protected override void ClearResults() => Groups.Clear();

    protected override void RemoveRows(IReadOnlySet<string> paths)
    {
        for (var i = Groups.Count - 1; i >= 0; i--)
        {
            var group = Groups[i];
            if (!group.Copies.Any(c => paths.Contains(c.Path)))
            {
                continue;
            }

            // Rebuilt from what is left, so the title and the suggested copy stay right.
            var left = group.Copies.Where(c => !paths.Contains(c.Path)).Select(c => c.Removal.File).ToList();
            Groups.RemoveAt(i);
            if (left.Count > 1)
            {
                var row = new DuplicateGroupRow(new DuplicateGroup(left[0].Length, left));
                Groups.Insert(i, row);
                Track(row.Copies);
            }
        }
    }

    /// <summary>Ticks every copy except the suggested one in each group, or clears all ticks.</summary>
    [RelayCommand]
    private void SelectExtras(bool select)
    {
        foreach (var row in Rows)
        {
            row.IsSelected = select && !row.IsSuggestedKeeper;
        }
    }
}
