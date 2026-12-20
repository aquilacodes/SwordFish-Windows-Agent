using CommunityToolkit.Mvvm.ComponentModel;
using SwordFish.Core;

namespace SwordFish.App.ViewModels;

/// <summary>A page in the sidebar. Pages receive each completed scan through <see cref="Load"/>.</summary>
public abstract partial class PageViewModel(string title, string glyph) : ObservableObject
{
    public string Title { get; } = title;

    /// <summary>Segoe Fluent Icons glyph shown in the sidebar.</summary>
    public string Glyph { get; } = glyph;

    [ObservableProperty]
    public partial string? Badge { get; set; }

    /// <summary>Result of the last action on this page, shown in a banner.</summary>
    [ObservableProperty]
    public partial string? Message { get; set; }

    [ObservableProperty]
    public partial bool MessageIsError { get; set; }

    public virtual void Load(FullScanResult result)
    {
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void DismissMessage() => Message = null;

    protected void Report(string message, bool isError = false)
    {
        Message = message;
        MessageIsError = isError;
    }
}
