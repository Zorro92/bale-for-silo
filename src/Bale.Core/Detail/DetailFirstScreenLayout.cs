using Bale.Core.Browse;

namespace Bale.Core.Detail;

public readonly record struct DetailTypeRamp(
    double TitleLine, double Metadata, double SynopsisLine, double Credit,
    double VideoDetails, double Actions, double SeasonTab);

public readonly record struct DetailFirstRow(
    double Heading, double Art, double CaptionGap, double Caption, double LineGap, double Secondary, double FocusReserve);

public readonly record struct DetailRowPlacement(double Gap, double Top, double ArtTop, double CaptionBottom, double Bottom);

/// <summary>Fits the Detail hero and the first card row into a symmetric vertical title-safe frame.</summary>
public sealed record DetailFirstScreenLayout(
    double SafeTop, double SafeBottom, double Margin, double Unit, double LandingBarBottom, DetailTypeRamp Type)
{
    public const int TitleLines = 2;
    public const int SynopsisLines = 3;
    public const double InterLineSpacing = 2478d / 2048;

    public double HeroTop => SafeTop + Margin;
    public double FirstRowBottom => SafeBottom - Margin;
    public double TitleHeight => TitleLines * Type.TitleLine;
    public double SynopsisHeight => SynopsisLines * Type.SynopsisLine;
    public double TitleBlockHeight => TitleHeight + Type.Metadata + SynopsisHeight + Type.Credit + 3 * Unit;
    public double StripTop => HeroTop + TitleBlockHeight + Unit;
    public double ActionsTop => StripTop + Type.VideoDetails + Unit;
    public double ActionsBottom => ActionsTop + Type.Actions;
    public double SeasonBandTop => ActionsBottom + Unit;
    public double SeasonInset => 2 * Unit;
    public double SeasonBandHeight => 2 * SeasonInset + Type.SeasonTab;
    public double RailInset => 3 * Unit;
    public double HeaderGap => 2 * Unit;

    public double HeroShift => LandingBarBottom + Unit;
    public double LandingTitleTop => HeroTop + HeroShift;
    public double LandingRowsTop => StripTop + HeroShift + Type.VideoDetails + Unit;

    public double RailHeight(DetailFirstRow row) =>
        2 * RailInset + row.Art + row.CaptionGap + row.Caption + row.LineGap + row.Secondary;

    public DetailRowPlacement PlaceFirstRow(DetailFirstRow row, bool series)
    {
        var precedingBottom = series ? SeasonBandTop + SeasonBandHeight : ActionsBottom;
        var heading = row.Heading == 0 ? 0 : row.Heading + HeaderGap;
        var top = FirstRowBottom - heading - RailHeight(row) - row.FocusReserve;
        var gap = top - precedingBottom;
        if (gap < Unit)
            throw new ArgumentOutOfRangeException(nameof(row), "The first row needs at least one unit of clearance above it.");

        var artTop = top + heading + RailInset;
        return new DetailRowPlacement(gap, top, artTop, FirstRowBottom - RailInset - row.FocusReserve, FirstRowBottom);
    }

    public static double FitLine(double fontSize, double extra = 0) =>
        Math.Ceiling((fontSize * InterLineSpacing + extra) * 2) / 2;

    public static double FocusReserve(double value) => -RailSlotLayout.FloorToHalf(-value);
}
