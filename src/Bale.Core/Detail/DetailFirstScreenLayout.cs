using Bale.Core.Browse;

namespace Bale.Core.Detail;

public readonly record struct DetailTypeRamp(
    double TitleLine, double Metadata, double SynopsisLine, double Credit,
    double VideoDetails, double Actions, double SeasonTab);

public readonly record struct DetailFirstRow(
    double Heading, double Art, double CaptionGap, double Caption, double LineGap, double Secondary, double FocusReserve);

/// <param name="Gap">The one flexible gap: above the row, or on series Detail above the season band that heads it.</param>
/// <param name="SeasonBandTop">Series Detail: the season tabs' band, one season gap above the row.</param>
public readonly record struct DetailRowPlacement(
    double Gap, double Top, double ArtTop, double CaptionBottom, double Bottom, double? SeasonBandTop = null);

/// <summary>
/// The compact first screen (docs/design-review.md, "Detail first screen"): the top region, the info box top-anchored
/// right under it, exactly one complete row bottom-anchored on a symmetric vertical title-safe frame, and one flexible
/// gap between them.
/// </summary>
public sealed record DetailFirstScreenLayout(
    double SafeTop, double SafeBottom, double Margin, double Unit, double LandingBarBottom, DetailTypeRamp Type)
{
    public const int TitleLines = 2;
    public const int SynopsisLines = 3;
    public const double InterLineSpacing = 2478d / 2048;

    /// <summary>The canvas the symmetric title-safe band sits in.</summary>
    public double CanvasHeight => SafeTop + SafeBottom;
    public double HeroTop => SafeTop + Margin;
    public double FirstRowBottom => SafeBottom - Margin;
    public double TitleHeight => TitleLines * Type.TitleLine;
    public double SynopsisHeight => SynopsisLines * Type.SynopsisLine;
    public double TitleBlockHeight => TitleHeight + Type.Metadata + SynopsisHeight + Type.Credit + 3 * Unit;
    public double StripTop => HeroTop + TitleBlockHeight + Unit;
    public double ActionsTop => StripTop + Type.VideoDetails + Unit;
    public double ActionsBottom => ActionsTop + Type.Actions;
    public double SeasonInset => 2 * Unit;
    public double SeasonBandHeight => 2 * SeasonInset + Type.SeasonTab;
    /// <summary>The fixed gap from the season band to the row under it.</summary>
    public double SeasonGap => Unit;
    public double RailInset => 3 * Unit;
    public double HeaderGap => 2 * Unit;

    public double HeroShift => LandingBarBottom + Unit;
    public double LandingTitleTop => HeroTop + HeroShift;
    /// <summary>The landing info box (title block and video details strip) ends here.</summary>
    public double LandingInfoBottom => StripTop + HeroShift + Type.VideoDetails;
    /// <summary>The top of the landing rows' viewport, one unit under the info box.</summary>
    public double LandingRowsTop => LandingInfoBottom + Unit;

    public double RailHeight(DetailFirstRow row, double? railInset = null)
    {
        var inset = railInset ?? RailInset;
        return 2 * inset + row.Art + row.CaptionGap + row.Caption + row.LineGap + row.Secondary;
    }

    /// <summary>Detail's first row; on a series the season band sits one season gap above it, below the flexible gap.</summary>
    public DetailRowPlacement PlaceFirstRow(DetailFirstRow row, bool series)
    {
        var (top, artTop, captionBottom) = Fit(row, HeaderGap, RailInset);
        double? seasonBandTop = series ? top - SeasonGap - SeasonBandHeight : null;
        var gap = (seasonBandTop ?? top) - ActionsBottom;
        if (gap < Unit)
            throw new ArgumentOutOfRangeException(nameof(row), "The first row needs at least one unit of clearance above it.");

        return new DetailRowPlacement(gap, top, artTop, captionBottom, FirstRowBottom, seasonBandTop);
    }

    /// <summary>
    /// A landing row (Home, library landings, For You) on the same bottom line as Detail's first row, with Browse's header
    /// gap and rail inset; its flexible gap is measured from the info box.
    /// </summary>
    public DetailRowPlacement PlaceLandingRow(DetailFirstRow row, double headerGap, double railInset)
    {
        var (top, artTop, captionBottom) = Fit(row, headerGap, railInset);
        var gap = top - LandingInfoBottom;
        if (gap < Unit)
            throw new ArgumentOutOfRangeException(nameof(row), "The landing row needs at least one unit of clearance above it.");

        return new DetailRowPlacement(gap, top, artTop, captionBottom, FirstRowBottom);
    }

    /// <summary>
    /// The space below every landing row, for the row kinds a landing page can show. While any row is bottom-anchored the
    /// next row's heading stays below the canvas, and the row above it ends at or above the rows' viewport.
    /// </summary>
    public double LandingRowGap(IEnumerable<DetailFirstRow> kinds, double headerGap, double railInset) => kinds.Max(row =>
        Math.Max(CanvasHeight - (FirstRowBottom - row.FocusReserve), PlaceLandingRow(row, headerGap, railInset).Top - LandingRowsTop));

    public static double FitLine(double fontSize, double extra = 0) =>
        Math.Ceiling((fontSize * InterLineSpacing + extra) * 2) / 2;

    public static double FocusReserve(double value) => -RailSlotLayout.FloorToHalf(-value);

    /// <summary>The row's heading, rail and focus reserve stacked up from <see cref="FirstRowBottom"/>.</summary>
    private (double Top, double ArtTop, double CaptionBottom) Fit(DetailFirstRow row, double headerGap, double railInset)
    {
        var heading = row.Heading == 0 ? 0 : row.Heading + headerGap;
        var captionBottom = FirstRowBottom - row.FocusReserve - railInset;
        var top = FirstRowBottom - row.FocusReserve - RailHeight(row, railInset) - heading;
        return (top, top + heading + railInset, captionBottom);
    }
}
