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

    private readonly double _landingHeading;
    private readonly double _landingCaptionGap;
    private readonly double _landingThumbCaptionGap;
    private readonly double _landingCaptionTitle;
    private readonly double _landingCaptionLineGap;
    private readonly double _landingCaptionSubtitle;
    private readonly Dictionary<DetailFirstRow, DetailRowPlacement> _landingPlacements = new();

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

        // Landing rows (BrowsePage's RowTemplate) keep Browse's header gap, slot rail inset and Home card captions.
        _landingHeading = heading;
        _landingCaptionGap = metric("SkylineCaptionGapHome");
        _landingThumbCaptionGap = metric("SkylineCaptionGapThumb");
        _landingCaptionTitle = metric("SkylineCaptionTitleLineHeight");
        _landingCaptionLineGap = metric("SkylineCaptionLineGap");
        _landingCaptionSubtitle = metric("SkylineCaptionSubtitleLineHeight");
        LandingHeaderGap = metric("SkylineRowHeaderGap");

        // Check every Detail hero shape and landing row kind before publishing an overlay.
        // A future type ramp that exceeds the safe band leaves the default layout available.
        EpisodePlacement = Screen.PlaceFirstRow(Episodes, series: true);
        foreach (var row in new[] { Cast, Trailers, Posters })
        {
            Screen.PlaceFirstRow(row, series: false);
            Screen.PlaceFirstRow(row, series: true);
        }

        // A landing row's art is a poster, a square cover (audiobooks) or a thumbnail, with or without the second caption
        // line (CardView.SubtitleVisibility); StackPanel.Spacing keeps the line gap either way (AGENTS.md).
        foreach (var (art, thumb) in new[] { (poster.CardHeight, false), (poster.CardWidth, false), (landscape, true) })
        foreach (var subtitle in new[] { true, false })
        {
            var row = LandingRow(art, thumb, subtitle);
            _landingPlacements[row] = Screen.PlaceLandingRow(row, LandingHeaderGap, LandingRailInset);
        }
        LandingRowGap = Screen.LandingRowGap(_landingPlacements.Keys, LandingHeaderGap, LandingRailInset);
    }

    internal DetailFirstScreenLayout Screen { get; }
    internal DetailFirstRow Cast { get; }
    internal DetailFirstRow Trailers { get; }
    internal DetailFirstRow Posters { get; }
    internal DetailFirstRow Episodes { get; }
    internal DetailRowPlacement EpisodePlacement { get; }

    /// <summary>SkylineRowHeaderGap: MediaRail.HeaderGap on landing rows.</summary>
    internal double LandingHeaderGap { get; }

    /// <summary>SkylineBrowseSlotRailInset's top and bottom.</summary>
    internal double LandingRailInset => HomeRowVirtualization.RailVerticalInset;

    /// <summary>Every landing row kind, bottom-anchored on the first screen.</summary>
    internal IReadOnlyDictionary<DetailFirstRow, DetailRowPlacement> LandingPlacements => _landingPlacements;

    /// <summary>SkylineRowGap: the space below each landing row (<see cref="DetailFirstScreenLayout.LandingRowGap"/>).</summary>
    internal double LandingRowGap { get; }

    /// <summary>A landing row's kind: its tallest art (HomeRowVirtualization.CardHeight, on the half-epx grid) and caption lines.</summary>
    internal DetailFirstRow LandingRow(MediaRow row) =>
        LandingRow(RailSlotLayout.RoundToHalf(HomeRowVirtualization.CardHeight(row, useSlotLayout: true)),
            row.Shape == CardShape.Landscape, row.Cards.Any(card => !string.IsNullOrEmpty(card.Subtitle)));

    internal DetailRowPlacement LandingPlacement(MediaRow row) => _landingPlacements[LandingRow(row)];

    /// <summary>
    /// From the top of the rows' viewport to the row, when the row is bottom-anchored: the first row's top padding and
    /// the scroll position every row pins to. 0 for a row kind the constructor did not place.
    /// </summary>
    internal double LandingLeadGap(MediaRow row) =>
        _landingPlacements.TryGetValue(LandingRow(row), out var placement) ? placement.Top - Screen.LandingRowsTop : 0;

    private DetailFirstRow LandingRow(double art, bool thumb, bool subtitle) =>
        WithFocus(new(_landingHeading, art, thumb ? _landingThumbCaptionGap : _landingCaptionGap, _landingCaptionTitle,
            _landingCaptionLineGap, subtitle ? _landingCaptionSubtitle : 0, 0), RailFocusVisual.Card);

    private static DetailFirstRow WithFocus(DetailFirstRow row, RailFocusVisual visual)
    {
        var captions = row.CaptionGap + row.Caption + row.LineGap + row.Secondary;
        var artBeyondCaptions = CardRailMetrics.Headroom(row.Art, visual) - captions;
        var scale = visual == RailFocusVisual.Trailer ? CardRailMetrics.TrailerScale : CardRailMetrics.ArtScale;
        var captionDrop = CardRailMetrics.CaptionFocusDrop(row.Art, scale, row.CaptionGap);
        return row with { FocusReserve = DetailFirstScreenLayout.FocusReserve(Math.Max(artBeyondCaptions, captionDrop)) };
    }
}
