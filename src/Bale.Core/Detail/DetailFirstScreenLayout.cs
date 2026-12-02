using Bale.Core.Browse;

namespace Bale.Core.Detail;

public readonly record struct DetailTypeRamp(
    double TitleLine, double Metadata, double SynopsisLine, double Credit,
    double VideoDetails, double Actions, double SeasonTab);

public readonly record struct DetailFirstRow(
    double Heading, double Art, double CaptionGap, double Caption, double LineGap, double Secondary, double FocusReserve);

/// <param name="Gap">The flexible gap above the row's heading (on a series, its season band).</param>
/// <param name="SeasonBandTop">Series Detail: the season tabs' band, which heads the episode row on the Detail line.</param>
public readonly record struct DetailRowPlacement(
    double Gap, double Top, double ArtTop, double CaptionBottom, double Bottom, double? SeasonBandTop = null);

/// <summary>
/// The compact first screen (docs/design-review.md, "Detail first screen"). One info box, the same on landing pages and
/// Detail so nothing moves when Detail opens: [title] · section gap · [metadata, synopsis, credit] · section gap · [video
/// details], then on Detail · section gap · [actions]. Below it each page family has one heading line, the lowest that lets
/// the tallest row kind that can come first end on <see cref="FirstRowBottom"/>; every first row hangs from it, so headings
/// and art tops align and shorter kinds leave their spare space at the bottom. Landing pages share
/// <see cref="LandingHeadingTop"/>. Detail shares <see cref="DetailHeadingTop"/>: cast, else trailers on a movie or other
/// leaf page, and on a series or an episode routed to it the episodes, whose heading is the season band. Poster rows come
/// first only on a leaf page with neither cast nor trailers (<see cref="PlaceFallbackFirstRow"/>). Whatever space is left
/// is one flexible gap above the line. The Detail line never comes closer than a unit to the actions: a row that then
/// cannot end on the bottom line runs past it by <see cref="Shortfall"/> (owner, 2026-12-02: report it, keep the sizes).
/// </summary>
public sealed record DetailFirstScreenLayout(
    double SafeTop, double SafeBottom, double Margin, double Unit, double LandingBarBottom, DetailTypeRamp Type,
    double LandingHeadingTop, double DetailHeadingTop)
{
    /// <summary>The full title slot (owner, 2026-12-02): two title lines, or the logo up to that height.</summary>
    public const int TitleLines = 2;

    /// <summary>The synopsis keeps three lines (owner, 2026-12-02).</summary>
    public const int SynopsisLines = 3;

    /// <summary>Every section gap in the info box is four units, 8 epx, on every page type (owner, 2026-12-02).</summary>
    public const int SectionGapUnits = 4;

    public const double InterLineSpacing = 2478d / 2048;

    public double CanvasHeight => SafeTop + SafeBottom;

    /// <summary>
    /// The title or logo slot's top on landing and Detail alike (owner, 2026-12-02): one section gap under the landing bar
    /// (SkylineBarTop + SkylineBarHeight), which Detail fades out.
    /// </summary>
    public double HeroTop => LandingBarBottom + SectionGap;

    public double FirstRowBottom => SafeBottom - Margin;
    public double SectionGap => SectionGapUnits * Unit;

    public double TitleHeight => TitleLines * Type.TitleLine;

    public double SynopsisHeight => SynopsisLines * Type.SynopsisLine;

    /// <summary>Title, a section gap, then metadata, synopsis and credit one unit apart.</summary>
    public double TitleBlockHeight => TitleHeight + SectionGap + Type.Metadata + Unit + SynopsisHeight + Unit + Type.Credit;

    public double StripTop => HeroTop + TitleBlockHeight + SectionGap;

    /// <summary>The info box (title block and video details strip) ends here on every page.</summary>
    public double LandingInfoBottom => StripTop + Type.VideoDetails;

    /// <summary>The top of the landing rows' viewport, one unit under the info box.</summary>
    public double LandingRowsTop => LandingInfoBottom + Unit;

    public double ActionsTop => LandingInfoBottom + SectionGap;
    public double ActionsBottom => ActionsTop + Type.Actions;
    public double SeasonInset => 2 * Unit;
    /// <summary>The season tabs with room for their focus ring: a series episode row's heading.</summary>
    public double SeasonBandHeight => 2 * SeasonInset + Type.SeasonTab;

    public double RailInset => 3 * Unit;
    public double HeaderGap => 2 * Unit;

    public double RailHeight(DetailFirstRow row, double railInset) =>
        2 * railInset + row.Art + row.CaptionGap + row.Caption + row.LineGap + row.Secondary;

    public double RowHeight(DetailFirstRow row, double headerGap, double railInset) =>
        row.Heading + headerGap + RailHeight(row, railInset) + row.FocusReserve;

    /// <summary>
    /// A page family's heading line: from it the tallest row kind that can come first, focus reserve included, ends on
    /// <see cref="FirstRowBottom"/>.
    /// </summary>
    public double HeadingLine(IEnumerable<DetailFirstRow> kinds, double headerGap, double railInset) =>
        FirstRowBottom - kinds.Max(row => RowHeight(row, headerGap, railInset));

    /// <summary>
    /// Detail's line: the tallest first-row kind ends on the bottom line from it, but it never comes closer than a unit to
    /// the actions. Then the rows that cannot end on the bottom line run past it (<see cref="Shortfall"/>).
    /// </summary>
    public double DetailLine(IEnumerable<DetailFirstRow> kinds) =>
        Math.Max(HeadingLine(kinds, HeaderGap, RailInset), ActionsBottom + Unit);

    /// <summary>
    /// Detail's first row on <see cref="DetailHeadingTop"/>, right under the actions. On a series page the row is the
    /// episodes and its heading is the season band (the row's <see cref="DetailFirstRow.Heading"/>), which an empty season keeps.
    /// </summary>
    public DetailRowPlacement PlaceFirstRow(DetailFirstRow row, bool series) =>
        Place(row, HeaderGap, RailInset, DetailHeadingTop, DetailHeadingTop - ActionsBottom, overflow: true)
            with { SeasonBandTop = series ? DetailHeadingTop : null };

    /// <summary>
    /// A leaf page with neither cast nor trailers opens on a poster row, the only time posters come first (owner,
    /// 2026-12-02). It hangs from the Detail line when it fits there; taller, it rises until it ends on the bottom line,
    /// but no closer than a unit to the actions.
    /// </summary>
    public DetailRowPlacement PlaceFallbackFirstRow(DetailFirstRow row)
    {
        var headingTop = Math.Max(Math.Min(DetailHeadingTop, HeadingLine([row], HeaderGap, RailInset)), ActionsBottom + Unit);
        return Place(row, HeaderGap, RailInset, headingTop, headingTop - ActionsBottom, overflow: true);
    }

    /// <summary>How far a placed row runs past the bottom line (0 when it fits).</summary>
    public double Shortfall(DetailRowPlacement placement) => Math.Max(0, placement.Bottom - FirstRowBottom);

    /// <summary>A landing row (Home, library landings, For You) with Browse's header gap and rail inset.</summary>
    public DetailRowPlacement PlaceLandingRow(DetailFirstRow row, double headerGap, double railInset) =>
        Place(row, headerGap, railInset, LandingHeadingTop, LandingHeadingTop - LandingInfoBottom);

    /// <summary>
    /// The space below every landing row: while any row sits on the landing line the next row's heading stays below the
    /// canvas, and the row above ends at or above the rows' viewport.
    /// </summary>
    public double LandingRowGap(IReadOnlyDictionary<DetailFirstRow, DetailRowPlacement> rows) =>
        Math.Max(LandingHeadingTop - LandingRowsTop, rows.Max(row => GapToNextScreen(row.Key, row.Value)));

    /// <summary>The clearance from a row's resting bottom to the canvas edge.</summary>
    public double GapToNextScreen(DetailFirstRow row, DetailRowPlacement placement) =>
        Math.Max(0, CanvasHeight - (placement.Bottom - row.FocusReserve));

    public static double FitLine(double fontSize, double extra = 0) =>
        Math.Ceiling((fontSize * InterLineSpacing + extra) * 2) / 2;

    public static double FocusReserve(double value) => -RailSlotLayout.FloorToHalf(-value);

    private DetailRowPlacement Place(DetailFirstRow row, double headerGap, double railInset, double headingTop, double gap,
        bool overflow = false)
    {
        var bottom = headingTop + RowHeight(row, headerGap, railInset);
        if (gap < Unit || (!overflow && bottom > FirstRowBottom))
            throw new ArgumentOutOfRangeException(nameof(row), $"First row clearance is {gap} epx and its bottom is {bottom} epx.");

        return new(gap, headingTop, headingTop + row.Heading + headerGap + railInset,
            bottom - row.FocusReserve - railInset, bottom);
    }
}
