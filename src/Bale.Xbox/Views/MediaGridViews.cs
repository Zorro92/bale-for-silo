using Bale.Xbox.Services;
using Windows.UI.Xaml;

namespace Bale.Xbox.Views;

/// <summary>
/// A first-load placeholder in a media grid's geometry (Components/PosterSkeletons.swift:5-12): the card's art as a
/// quiet static fill, no caption or shimmer, in the same columns, headroom and row gap as a card
/// (TVLibraryGridView.swift:193-207). Partial for Native AOT's XAML collection projection.
/// </summary>
public sealed partial class MediaGridSkeletonView
{
    internal MediaGridSkeletonView(MediaGridSlot slot, double posterAspectRatio)
    {
        Width = slot.CardWidth;
        Height = MediaGridLayout.CardHeight(slot.CardWidth, posterAspectRatio);
        var margin = MediaGridLayout.CardMargin(Width, Height, slot.ColumnWidth);
        // An ItemsControl has no item margin of its own: the placeholder carries the column gap.
        Margin = new Thickness(margin.Left, margin.Top, margin.Right + MediaGridLayout.ColumnGap, margin.Bottom);
    }

    public double Width { get; }
    public double Height { get; }
    public Thickness Margin { get; }

    /// <summary>Two rows of 2:3 placeholders for <paramref name="slot"/> (TVLibraryGridView.swift:204: 12 at six columns).</summary>
    // A concrete List, as ItemsSource gets everywhere else: CsWinRT's AOT generator projects the type it sees assigned.
    internal static List<MediaGridSkeletonView> Rows(MediaGridSlot slot) =>
        Enumerable.Range(0, MediaGridLayout.SkeletonCount(slot)).Select(_ => new MediaGridSkeletonView(slot, 2d / 3)).ToList();
}
