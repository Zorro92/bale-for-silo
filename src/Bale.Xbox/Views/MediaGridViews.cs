using Bale.Core.Browse;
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
    internal MediaGridSkeletonView(RailSlotLayout slot, bool aligned)
    {
        Width = slot.CardWidth;
        Height = slot.CardHeight;
        var headroom = aligned ? LayoutV2.Tokens.FocusReach : MediaGridLayout.Headroom(Height);
        // An ItemsControl has no item margin of its own: the placeholder carries the column gap.
        var height = aligned ? LayoutV2.Tokens.GridRowPitch - Height : MediaGridLayout.RowGap;
        Margin = new Thickness(0, headroom, slot.Gap, height - headroom);
    }

    public double Width { get; }
    public double Height { get; }
    public Thickness Margin { get; }

    /// <summary>Two rows of 2:3 placeholders for <paramref name="slot"/> (TVLibraryGridView.swift:204: 12 at six columns).</summary>
    // A concrete List, as ItemsSource gets everywhere else: CsWinRT's AOT generator projects the type it sees assigned.
    internal static List<MediaGridSkeletonView> Rows(RailSlotLayout slot, bool aligned) =>
        Enumerable.Range(0, slot.VisibleSlots * MediaGridLayout.SkeletonRows).Select(_ => new MediaGridSkeletonView(slot, aligned)).ToList();
}
