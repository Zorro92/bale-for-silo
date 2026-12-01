using Bale.Core.Browse;

namespace Bale.Xbox.Services;

/// <summary>
/// Geometry for Home's lazily built rows (docs/ui-memory.md, "Virtualized Home return"): a rebuilt Home builds the
/// rows whose rail shows on screen and its focused row first, the rows one beyond them after the return, and the rest
/// when scrolling reaches them. Placeholder heights keep the page's extent, so the focused row's top and every scroll
/// offset stay exact. No UWP/XAML types, so the estimates and plans are tested on Linux.
/// </summary>
internal static class HomeRowVirtualization
{
    /// <summary>RowsScroller's viewport: the 540 epx canvas below SkylineLandingRowsInset's 270 epx marquee band.</summary>
    internal const double DefaultViewportHeight = 270.0;

    /// <summary>SkylineRowGap: each row's bottom margin, outside its measured height.</summary>
    internal const double RowBottomMargin = 14.0;

    /// <summary>SkylineRowHeaderGap: the row StackPanel's Spacing between header and rail.</summary>
    internal const double HeaderToRailGap = 12.0;

    /// <summary>SkylineBrowseRailInset top + bottom (7 + 7); RailLayout keeps that net sum around the focus envelope.</summary>
    internal const double RailVerticalInset = 14.0;

    /// <summary>SkylineBrowseHeaderInset's bottom margin.</summary>
    internal const double HeaderBottomMargin = 4.0;

    /// <summary>SkylineSectionHeaderStyle's LineHeight (BlockLineHeight).</summary>
    internal const double HeaderTitleLineHeight = 18.92;

    /// <summary>SkylineBrowseProgressIconStyle's Height (progress rows).</summary>
    internal const double ProgressIconHeight = 22.0;

    /// <summary>SkylineSeeAllButtonStyle: its 17.2 line height plus 4 + 4 padding.</summary>
    internal const double SeeAllButtonHeight = 25.2;

    /// <summary>SkylineCaptionTitleLineHeight.</summary>
    internal const double CaptionTitleLineHeight = 16.0;

    /// <summary>SkylineCaptionLineGap. StackPanel.Spacing counts a collapsed subtitle too (AGENTS.md), so it is always there.</summary>
    internal const double CaptionLineGap = 2.0;

    /// <summary>SkylineCaptionSubtitleLineHeight.</summary>
    internal const double CaptionSubtitleLineHeight = 15.5;

    internal const double PosterWidth = 88.0;
    internal const double PosterHeight = 132.0;
    internal const double ThumbHeight = 180.0 * 9.0 / 16.0;

    /// <summary>MediaCardKind.HomePoster / HomeLandscape caption spacing (CardView.CaptionSpacing).</summary>
    internal const double PosterCaptionSpacing = 11.0;
    internal const double LandscapeCaptionSpacing = 7.0;

    /// <summary>The header grid and its bottom margin: the title, the progress icon, or See all, whichever is tallest.</summary>
    internal static double EstimateHeaderHeight(MediaRow row)
    {
        var content = HeaderTitleLineHeight;
        if (row.Shape == CardShape.Landscape) content = Math.Max(content, ProgressIconHeight);
        if (row.OffersSeeAll) content = Math.Max(content, SeeAllButtonHeight);
        return content + HeaderBottomMargin;
    }

    /// <summary>Where the rail's resting box starts below the row's top; the header above it is drawn while the row waits.</summary>
    internal static double EstimateRailTop(MediaRow row) => EstimateHeaderHeight(row) + HeaderToRailGap;

    /// <summary>
    /// A built row's height without its bottom margin, from Skyline.xaml and MediaCards.xaml (BrowsePage's RowTemplate).
    /// Only for rows never measured: a measured height (BrowseTreeView.RowHeights) always wins.
    /// </summary>
    internal static double EstimateInnerRowHeight(MediaRow row)
    {
        var landscape = row.Shape == CardShape.Landscape;
        var art = landscape
            ? ThumbHeight
            : row.Cards.Count > 0 ? row.Cards.Max(card => PosterWidth / card.PosterAspectRatio) : PosterHeight;
        var captionSpacing = landscape ? LandscapeCaptionSpacing : PosterCaptionSpacing;
        var caption = CaptionTitleLineHeight + CaptionLineGap
            + (row.Cards.Any(card => !string.IsNullOrEmpty(card.Subtitle)) ? CaptionSubtitleLineHeight : 0);
        return EstimateRailTop(row) + RailVerticalInset + art + captionSpacing + caption;
    }

    /// <summary>Each row's height: the one measured when Home was left, else the estimate.</summary>
    internal static double[] ResolveInnerRowHeights(IReadOnlyList<MediaRow> rows, IReadOnlyDictionary<string, double>? measured)
    {
        var heights = new double[rows.Count];
        for (var i = 0; i < rows.Count; i++)
        {
            heights[i] = measured is not null && measured.TryGetValue(rows[i].Id, out var height) && height > 0
                ? height
                : EstimateInnerRowHeight(rows[i]);
        }
        return heights;
    }

    /// <summary>From one row's top to the next one's.</summary>
    internal static double RowPitch(double innerHeight) => Math.Max(0, innerHeight) + RowBottomMargin;

    /// <summary>The top of row <paramref name="rowIndex"/> in the Rows stack.</summary>
    internal static double EstimateRowTop(IReadOnlyList<double> innerHeights, int rowIndex)
    {
        double top = 0;
        for (var i = 0; i < Math.Clamp(rowIndex, 0, innerHeights.Count); i++) top += RowPitch(innerHeights[i]);
        return top;
    }

    /// <summary>
    /// The page offset a rebuilt Home opens at: its focused row pinned under the marquee (PinRow), at that row's top in the
    /// rebuilt stack. Rows above it are placeholders of exactly these heights, so this is where layout puts the row even
    /// when a refresh moved it; Home was left with that row pinned, so unchanged rows give the saved offset back. The
    /// re-entry "rail" ablation keeps the saved offset as it was.
    /// </summary>
    internal static double ReturnVerticalOffset(IReadOnlyList<double> innerHeights, int? focusedRow, double savedOffset,
        bool keepSavedOffset = false)
    {
        if (keepSavedOffset) return Math.Max(0, savedOffset);
        if (focusedRow is not { } row || row <= 0 || innerHeights.Count == 0) return 0;
        return EstimateRowTop(innerHeights, Math.Min(row, innerHeights.Count - 1));
    }

    /// <summary>
    /// The rows whose rail (art and captions) intersects the viewport. A row whose header alone peeks in at the bottom
    /// is not among them: its placeholder already draws that header.
    /// </summary>
    internal static RowRealizationWindow VisibleRails(IReadOnlyList<double> innerHeights, IReadOnlyList<double> railTops,
        double verticalOffset, double viewportHeight)
    {
        var top = Math.Max(0, verticalOffset);
        var bottom = top + (viewportHeight > 0 ? viewportHeight : DefaultViewportHeight);
        int first = -1, last = -1;
        double y = 0;
        for (var i = 0; i < innerHeights.Count && y < bottom; i++)
        {
            var railTop = y + (i < railTops.Count ? railTops[i] : 0);
            if (railTop < bottom && y + innerHeights[i] > top)
            {
                if (first < 0) first = i;
                last = i;
            }
            y += RowPitch(innerHeights[i]);
        }
        return first < 0 ? RowRealizationWindow.Empty : new(first, last);
    }

    /// <summary>
    /// What to build, nearest first: with <paramref name="buffer"/> 0 the visible rails and the focused row (needed now),
    /// with 1 also one row beyond both on either side (built ahead). Nearest to the focused row (else the first visible
    /// one) first, the row below before the one above.
    /// </summary>
    internal static IReadOnlyList<int> RowsToBuild(IReadOnlyList<double> innerHeights, IReadOnlyList<double> railTops,
        double verticalOffset, double viewportHeight, int? focusedRow, int buffer)
    {
        var count = innerHeights.Count;
        var rows = new HashSet<int>();
        void Around(int from, int to)
        {
            for (var i = Math.Max(0, from - buffer); i <= Math.Min(count - 1, to + buffer); i++) rows.Add(i);
        }

        var visible = VisibleRails(innerHeights, railTops, verticalOffset, viewportHeight);
        if (!visible.IsEmpty) Around(visible.Start, visible.End);
        if (focusedRow is { } focused && focused >= 0 && focused < count) Around(focused, focused);
        var anchor = focusedRow is { } f && f >= 0 && f < count ? f : visible.IsEmpty ? 0 : visible.Start;
        return rows.OrderBy(i => Math.Abs(i - anchor)).ThenBy(i => i < anchor).ToList();
    }
}

/// <summary>An inclusive range of row indices; <see cref="Empty"/> when End &lt; Start.</summary>
internal readonly record struct RowRealizationWindow(int Start, int End)
{
    internal static readonly RowRealizationWindow Empty = new(0, -1);

    internal bool IsEmpty => End < Start;

    internal int Count => IsEmpty ? 0 : End - Start + 1;

    internal bool Contains(int index) => !IsEmpty && index >= Start && index <= End;
}
