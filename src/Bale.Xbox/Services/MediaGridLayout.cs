using Bale.Core.Browse;
using Bale.Xbox.Views;

namespace Bale.Xbox.Services;

/// <summary>
/// One page's media grid (Stage 4, docs/ui-structure-audit.md): its column count, card family and, where tvOS draws
/// fixed-size cards in flexible columns, the card width. Pages pick a preset and pass its insets through their padding;
/// the geometry comes from <see cref="MediaGridLayout"/>, never from page-local widths or margins.
/// </summary>
internal readonly record struct MediaGridSpec(int Columns, MediaCardKind Kind, double FixedCardWidth = 0, bool FitColumns = false)
{
    /// <summary>
    /// Library Browse, Library Collections and Person's filmography: six columns of grid posters, captions centred
    /// (TVCatalogGrid.swift:24,41-42,115; TVLibraryGridView.swift:220-235; TVLibraryCollectionsView.swift:93-104;
    /// PersonDetailView.swift:425-437). tvOS draws 130 epx posters; at the 48 epx sides they fill their column.
    /// </summary>
    public static MediaGridSpec Posters { get; } = new(6, MediaCardKind.GridPoster);

    /// <summary>
    /// History, Section catalog and Collection detail: CatalogGrid's six columns of Home cards, captions left
    /// (CatalogGrid.swift:35-44,255-277; HistoryView.swift:49; SectionCatalogView.swift:82; CollectionsView.swift:864).
    /// </summary>
    public static MediaGridSpec Catalog { get; } = new(6, MediaCardKind.GridHomePoster);

    /// <summary>
    /// Watchlist and Favorites (D6): eight columns of dense 88 epx Home cards (WatchlistView.swift:38-43,201,249-252;
    /// FavoritesView.swift:331-336,547-550; SiloTheme.swift:356 densePosterCardWidth 176 pt).
    /// </summary>
    public static MediaGridSpec SavedList { get; } = new(8, MediaCardKind.GridHomePoster, FixedCardWidth: 88);

    /// <summary>
    /// Search (D5): 110 epx posters, as many columns as fit, at most six (SearchView.swift:281-291 cardWidth 220 pt;
    /// TVCatalogGrid.swift:50-61 with AdaptiveLayout.swift widthFittedPosters). Six fit inside the 48 epx sides;
    /// tvOS's narrower full-screen column fits five.
    /// </summary>
    public static MediaGridSpec Search { get; } = new(6, MediaCardKind.GridPoster, FixedCardWidth: 110, FitColumns: true);
}

/// <summary>
/// A measured grid: the columns laid out, each wrap-grid slot (its card column plus the trailing column gap) and the
/// card drawn in it. A fixed card narrower than its column is centred in it, as tvOS centres fixed-width cards in
/// flexible columns (TVCatalogGrid.swift:140, WatchlistView.swift:229).
/// </summary>
internal readonly record struct MediaGridSlot(int Columns, double ItemWidth, double CardWidth)
{
    public double ColumnWidth => ItemWidth - MediaGridLayout.ColumnGap;
}

/// <summary>A grid card's own margin inside its container (no XAML types, so the Linux tests can use it).</summary>
internal readonly record struct MediaGridCardMargin(double Left, double Top, double Right, double Bottom);

internal static class MediaGridLayout
{
    /// <summary>TVCatalogGrid.swift:41 (40 pt): every container's trailing margin (SkylineMediaGridItemMargin).</summary>
    public const double ColumnGap = 20;

    /// <summary>TVCatalogGrid.swift:42 (60 pt): from a caption's bottom to the next row's art, focus headroom included.</summary>
    public const double RowGap = 30;

    /// <summary>TVLibraryGridView.swift:193-207: Library Browse's first load shows two rows of placeholders.</summary>
    public const int SkeletonRows = 2;

    /// <summary>
    /// Slots for <paramref name="available"/>: the grid's width inside its padding. The right padding is the side inset
    /// less <see cref="ColumnGap"/>, since the last slot's trailing gap is part of it (CatalogGridLayout rounds whole
    /// slots down so the last column never wraps).
    /// </summary>
    public static MediaGridSlot Measure(double available, MediaGridSpec spec)
    {
        if (spec.Columns <= 0) throw new ArgumentOutOfRangeException(nameof(spec));
        var columns = spec.Columns;
        if (spec.FitColumns && spec.FixedCardWidth > 0)
        {
            // AdaptiveColumns.widthFittedPosters: as many fixed cards and gaps as fit, at least one column.
            columns = Math.Clamp((int)Math.Floor(Math.Max(0, available) / (spec.FixedCardWidth + ColumnGap)), 1, spec.Columns);
        }

        var layout = CatalogGridLayout.Measure(available, columns, ColumnGap);
        var card = spec.FixedCardWidth > 0 ? Math.Min(spec.FixedCardWidth, layout.CardWidth) : layout.CardWidth;
        return new MediaGridSlot(columns, layout.ItemWidth, card);
    }

    /// <summary>Card art height: 2:3 posters, square audiobook covers (MediaCard.PosterAspectRatio).</summary>
    public static double CardHeight(double cardWidth, double posterAspectRatio) => cardWidth / posterAspectRatio;

    /// <summary>
    /// The focus envelope above a grid card's art (its ring, glow and 1.05 lift; TVCardFocusStyle.swift:5,71), kept
    /// inside each item so bring-into-view includes it. On the 960×540 canvas every grid card is under 228 epx tall,
    /// so this is <see cref="CardRailMetrics.GridTopInset"/> on every grid and header gaps can subtract it.
    /// </summary>
    public static double Headroom(double cardHeight) => Math.Max(CardRailMetrics.GridTopInset, CardRailMetrics.Headroom(cardHeight));

    /// <summary>
    /// A grid card's margin: the headroom above its art, the rest of <see cref="RowGap"/> below its caption, and any
    /// column space a fixed card leaves split on both sides, so the container is exactly one column wide.
    /// </summary>
    public static MediaGridCardMargin CardMargin(double cardWidth, double cardHeight, double columnWidth)
    {
        var top = Headroom(cardHeight);
        var side = columnWidth > cardWidth ? (columnWidth - cardWidth) / 2 : 0;
        return new MediaGridCardMargin(side, top, side, Math.Max(0, RowGap - top));
    }

    /// <summary>Placeholder cards for a first load: whole rows of the measured grid.</summary>
    public static int SkeletonCount(MediaGridSlot slot) => slot.Columns * SkeletonRows;
}
