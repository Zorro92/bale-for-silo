using Bale.Core.Browse;
using Bale.Core.Detail;

namespace Bale.Xbox.Services;

/// <summary>Measures the compact preview using Skyline's type tokens and the shared rail geometry.</summary>
internal sealed class DetailPreviewLayout
{
    // All vertical gaps, except the solved gap before the first row, use this unit.
    private const double Unit = 2;
    internal const double MetadataFontSize = 12;
    internal const double RatingFontSize = 9;
    internal const double RatingPaddingAndBorder = 4.5;

    internal DetailPreviewLayout(Func<string, double> metric)
    {
        var type = new DetailTypeRamp(
            RailSlotLayout.RoundToHalf(metric("SkylineDetailTitleLineHeight")),
            Math.Max(DetailFirstScreenLayout.FitLine(MetadataFontSize), DetailFirstScreenLayout.FitLine(RatingFontSize, RatingPaddingAndBorder)),
            RailSlotLayout.RoundToHalf(metric("SkylineDetailSynopsisLineHeight")),
            DetailFirstScreenLayout.FitLine(metric("SkylineDetailCreditSize")),
            metric("SkylineDetailPlaybackSummaryHeight"),
            metric("SkylineDetailActionHeight"),
            metric("SkylineChipHeight"));
        Screen = new DetailFirstScreenLayout(DetailFocusScroll.TitleSafeInset, 540 - DetailFocusScroll.TitleSafeInset,
            2 * Unit, Unit, metric("SkylineBarTop") + metric("SkylineBarHeight"), type);

        var heading = metric("SkylineSectionHeaderLineHeight");
        var landscape = RailSlotLayout.HomeLandscape.CardHeight;
        var poster = RailSlotLayout.HomePoster;
        var castLine = metric("SkylineDetailCastLineHeight");
        Cast = WithFocus(new(heading, poster.CardWidth, 4 * Unit, castLine, Unit, castLine, 0), RailFocusVisual.Card);
        Trailers = WithFocus(new(heading, landscape, 3 * Unit, DetailFirstScreenLayout.FitLine(metric("SkylineDetailTrailerTitleSize")),
            3 * Unit, DetailFirstScreenLayout.FitLine(metric("SkylineDetailTrailerSecondarySize")), 0), RailFocusVisual.Trailer);
        Posters = WithFocus(new(heading, poster.CardHeight, 4 * Unit, metric("SkylineCaptionTitleLineHeight"), Unit,
            metric("SkylineCaptionSubtitleLineHeight"), 0), RailFocusVisual.Card);
        Episodes = WithFocus(new(0, landscape, 4 * Unit, metric("SkylineDetailEpisodeTitleLineHeight"), 2 * Unit,
            metric("SkylineDetailEpisodeMetadataLineHeight"), 0), RailFocusVisual.Episode);

        // Check both hero shapes before publishing an overlay. A future type ramp that
        // exceeds the safe band leaves the default layout available.
        EpisodePlacement = Screen.PlaceFirstRow(Episodes, series: true);
        foreach (var row in new[] { Cast, Trailers, Posters })
        {
            Screen.PlaceFirstRow(row, series: false);
            Screen.PlaceFirstRow(row, series: true);
        }
    }

    internal DetailFirstScreenLayout Screen { get; }
    internal DetailFirstRow Cast { get; }
    internal DetailFirstRow Trailers { get; }
    internal DetailFirstRow Posters { get; }
    internal DetailFirstRow Episodes { get; }
    internal DetailRowPlacement EpisodePlacement { get; }

    private static DetailFirstRow WithFocus(DetailFirstRow row, RailFocusVisual visual)
    {
        var captions = row.CaptionGap + row.Caption + row.LineGap + row.Secondary;
        var artBeyondCaptions = CardRailMetrics.Headroom(row.Art, visual) - captions;
        var scale = visual == RailFocusVisual.Trailer ? CardRailMetrics.TrailerScale : CardRailMetrics.ArtScale;
        var captionDrop = CardRailMetrics.CaptionFocusDrop(row.Art, scale, row.CaptionGap);
        return row with { FocusReserve = DetailFirstScreenLayout.FocusReserve(Math.Max(artBeyondCaptions, captionDrop)) };
    }
}
