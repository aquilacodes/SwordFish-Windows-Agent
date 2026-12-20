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

    public virtual void Load(FullScanResult result)
    {
    }
}
