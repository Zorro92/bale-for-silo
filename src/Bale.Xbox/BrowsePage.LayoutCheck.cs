#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Core.Layout;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    /// <summary>Home or a library landing for bale-debug.sh layout-check; null on For You, which it doesn't name.</summary>
    internal LayoutCheckPage? DebugLayoutCheckPage => _forYou ? null : _libraryId is null ? LayoutCheckPage.Home : LayoutCheckPage.Library;

    /// <summary>
    /// The landing elements layout-check measures (DebugServer.LayoutCheck.cs): the first rail's heading and cards and the
    /// second rail, by position. Null outside layout v2 or before a rail exists.
    /// </summary>
    internal DebugLayoutCheckParts? DebugLayoutCheckParts(LayoutCheckPage page)
    {
        if (!LayoutV2.Enabled) return null;
        var rails = DebugServer.Descendants(Rows).OfType<MediaRail>()
            .Where(rail => rail.Visibility == Visibility.Visible)
            .OrderBy(DebugServer.TopOf).ToList();
        if (rails.Count == 0) return null;
        var first = rails[0];
        var shape = first.DataContext is RowView { Row.Shape: CardShape.Landscape } ? LayoutCardShape.Wide : LayoutCardShape.Poster;
        var next = rails.Skip(1).FirstOrDefault();
        return new(page, DebugServer.Named(first, "HeaderTitle"), first, shape, next, next?.Title ?? "row 2");
    }
}
#endif
