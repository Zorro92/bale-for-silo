using System.Globalization;
using System.Xml.Linq;
using Bale.Core.Browse;
using Bale.Xbox.Services;

namespace Bale.Core.Tests;

public sealed class RailSlotLayoutTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void CalendarPresetProducesSymmetric124x186SlotsInsideXboxSafeLines()
    {
        var calendar = RailSlotLayout.Calendar;

        Assert.Equal(960, calendar.CanvasWidth);
        Assert.Equal(48, calendar.SafeInset);
        Assert.Equal(864, calendar.SafeWidth);
        Assert.Equal(6, calendar.VisibleSlots);
        Assert.Equal(20, calendar.Gap);
        Assert.Equal(10, calendar.MinBreathing);
        Assert.Equal(124, calendar.CardWidth);
        Assert.Equal(186, calendar.CardHeight);
        Assert.Equal(10, calendar.Breathing);
        Assert.Equal(58, calendar.SideInset);
        Assert.Equal(38, calendar.TrailingInset);
        Assert.Equal(58, calendar.FrameStart);
        Assert.Equal(902, calendar.FrameEnd);
        Assert.Equal(144, calendar.Pitch);
        Assert.Equal(248, calendar.PosterPixelWidth);
        Assert.Equal(372, calendar.PosterPixelHeight);
    }

    [Fact]
    public void FloorToHalfKeepsEdgesOnWhole1080pPixelsAndBalancesBreathing()
    {
        // (864 - 2*10 - 4*20) / 5 = 764 / 5 = 152.8 -> floors to 152.5 epx (305 px at 1080p).
        var fiveUp = RailSlotLayout.Measure(visibleSlots: 5, gap: 20, minBreathing: 10);

        Assert.Equal(152.5, fiveUp.CardWidth);
        Assert.Equal(229, fiveUp.CardHeight); // RoundToHalf(152.5 * 1.5 = 228.75) = 229
        Assert.Equal(0, (fiveUp.CardWidth * 2) % 1);
        Assert.Equal(0, (fiveUp.CardHeight * 2) % 1);
        Assert.Equal(10.75, fiveUp.Breathing, precision: 6);
        Assert.Equal(fiveUp.FrameStart - fiveUp.SafeInset, (fiveUp.CanvasWidth - fiveUp.SafeInset) - fiveUp.FrameEnd, precision: 6);
        Assert.True(fiveUp.Breathing >= fiveUp.MinBreathing);
        Assert.True(fiveUp.FitsWithinSafeLines(CardRailMetrics.ArtScale));
    }

    [Fact]
    public void EveryXboxRailUsingTheRuleKeepsRestingCardsAndFocusGrowthInsideSafeLines()
    {
        Assert.NotEmpty(RailSlotLayout.XboxPresets);
        foreach (var layout in RailSlotLayout.XboxPresets)
        {
            Assert.True(layout.FrameStart >= layout.SafeInset);
            Assert.True(layout.FrameEnd <= layout.CanvasWidth - layout.SafeInset);
            Assert.Equal(layout.FrameStart - layout.SafeInset, (layout.CanvasWidth - layout.SafeInset) - layout.FrameEnd, precision: 6);
            Assert.True(layout.FitsWithinSafeLines(CardRailMetrics.ArtScale),
                $"Rail {layout} exceeds safe lines under {CardRailMetrics.ArtScale}x focus lift.");
            // Also verify Calendar's 2.5 epx focus ring stays inside the safe lines.
            Assert.True(layout.FitsWithinSafeLines(CardRailMetrics.ArtScale, ringOutset: 2.5));
            Assert.Equal(0, (layout.CardWidth * 2) % 1);
            Assert.Equal(0, (layout.CardHeight * 2) % 1);
        }
    }

    [Fact]
    public void SameRuleReproducesTvosCalendarConstantsAtApples80PtInset()
    {
        // tvOS documentation test: 1920 pt canvas, SiloTheme.safePadding = 80 pt,
        // CalendarDayShelf.cardSpacing = 40 pt, 6 slots -> SiloTheme.posterCardWidth = 260 pt (130 epx).
        var tvos = RailSlotLayout.Measure(
            visibleSlots: 6,
            gap: 40,
            minBreathing: 0,
            heightOverWidth: RailSlotLayout.PosterAspectRatio,
            canvasWidth: 1920,
            safeInset: 80);

        Assert.Equal(1760, tvos.SafeWidth);
        Assert.Equal(260, tvos.CardWidth);
        Assert.Equal(390, tvos.CardHeight);
        Assert.Equal(0, tvos.Breathing);
        Assert.Equal(80, tvos.FrameStart);
        Assert.Equal(1840, tvos.FrameEnd);
    }

    [Fact]
    public void RowOfSixStaysAtRestPositionForEveryCard()
    {
        var layout = RailSlotLayout.Calendar;
        double offset = 0;

        for (var i = 0; i < 6; i++)
        {
            offset = layout.ScrollOffset(i, itemCount: 6, offset);
            Assert.Equal(0, offset);
        }

        for (var i = 5; i >= 0; i--)
        {
            offset = layout.ScrollOffset(i, itemCount: 6, offset);
            Assert.Equal(0, offset);
        }

        // Smaller rows also stay at rest.
        Assert.Equal(0, layout.ScrollOffset(2, itemCount: 3, currentOffset: 0));
    }

    [Fact]
    public void RowOfEightWalksVisibleSlotsThenAdvancesByWholePitchAndMatchesStartAtEnd()
    {
        var layout = RailSlotLayout.Calendar;
        var pitch = layout.Pitch; // 144
        double offset = 0;

        // Forward: cards 0..5 sit in slots 1..6 with no scroll (no jump at card 6 / index 5).
        double[] expectedForward = [0, 0, 0, 0, 0, 0, pitch, 2 * pitch];
        for (var i = 0; i < 8; i++)
        {
            offset = layout.ScrollOffset(i, itemCount: 8, offset);
            Assert.Equal(expectedForward[i], offset);
            Assert.Equal(0, offset % pitch);
        }

        // At the end (offset = 288), the 6 visible cards (indices 2..7) span 58..902, identical to start.
        var visibleStart = layout.FrameStart + 2 * pitch - offset;
        var visibleEnd = layout.FrameStart + 7 * pitch + layout.CardWidth - offset;
        Assert.Equal(layout.FrameStart, visibleStart);
        Assert.Equal(layout.FrameEnd, visibleEnd);

        // Backward: cards 7..2 walk across visible slots at offset 288, then card 1 -> 144, card 0 -> 0.
        double[] expectedBackward = [2 * pitch, 2 * pitch, 2 * pitch, 2 * pitch, 2 * pitch, 2 * pitch, pitch, 0];
        for (var step = 0; step < 8; step++)
        {
            var i = 7 - step;
            offset = layout.ScrollOffset(i, itemCount: 8, offset);
            Assert.Equal(expectedBackward[step], offset);
            Assert.Equal(0, offset % pitch);
        }

        Assert.Equal(0, offset);
    }

    [Fact]
    public void RowOfTwentyWalksForwardAndBackInWholePitchStepsAndRestoresZero()
    {
        var layout = RailSlotLayout.Calendar;
        var pitch = layout.Pitch;
        const int count = 20;
        double offset = 0;

        // Forward press by press: 0..5 at 0, then 6..19 step by 1 pitch up to 14 * pitch.
        for (var i = 0; i < count; i++)
        {
            offset = layout.ScrollOffset(i, count, offset);
            var expected = i < layout.VisibleSlots ? 0 : (i - layout.VisibleSlots + 1) * pitch;
            Assert.Equal(expected, offset);
            Assert.Equal(0, offset % pitch);
        }

        Assert.Equal(14 * pitch, offset);

        // Backward press by press: 19..14 stay at 14 * pitch, then 13..0 step down by 1 pitch to 0.
        for (var i = count - 1; i >= 0; i--)
        {
            offset = layout.ScrollOffset(i, count, offset);
            var expected = i >= count - layout.VisibleSlots ? 14 * pitch : i * pitch;
            Assert.Equal(expected, offset);
            Assert.Equal(0, offset % pitch);
        }

        Assert.Equal(0, offset);
    }

    [Theory]
    [InlineData(144)]
    [InlineData(288)]
    [InlineData(2016)]
    [InlineData(58)] // Drifted offset still snaps cleanly back to 0 on index 0.
    public void ReturningToIndexZeroAlwaysRestoresOffsetZero(double currentOffset)
    {
        Assert.Equal(0, RailSlotLayout.Calendar.ScrollOffset(itemIndex: 0, itemCount: 20, currentOffset));
    }

    [Fact]
    public void CalendarSkylineTokensAndOnLaunchedOverlayMatchComputedLayout()
    {
        var calendar = RailSlotLayout.Calendar;
        var skyline = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "xbox-xaml", "Themes", "Skyline.xaml"));
        string Token(string key) => skyline.Root!.Elements().Single(e => (string?)e.Attribute(Xaml + "Key") == key).Value;

        Assert.Equal(calendar.CardWidth.ToString(CultureInfo.InvariantCulture), Token("SkylineCalendarPosterWidth"));
        Assert.Equal(calendar.CardHeight.ToString(CultureInfo.InvariantCulture), Token("SkylineCalendarPosterHeight"));
        Assert.Equal(
            $"{calendar.SideInset.ToString(CultureInfo.InvariantCulture)},12,{calendar.TrailingInset.ToString(CultureInfo.InvariantCulture)},12",
            Token("SkylineCalendarRailInset"));

        // CardRailMetrics.Layout preserves the computed insets with zero margin compensation.
        var (padding, margin) = CardRailMetrics.Layout(
            calendar.CardWidth,
            calendar.CardHeight,
            new RailInsets(calendar.SideInset, 12, calendar.TrailingInset, 12),
            RailFocusVisual.Calendar);
        Assert.Equal(new RailInsets(58, 12, 38, 12), padding);
        Assert.Equal(new RailInsets(0, 0, 0, 0), margin);

        // OnLaunched publishes RailSlotTokens without touching App() or mutating Source-loaded dictionaries.
        var appSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "App.xaml.cs"));
        var onLaunched = appSource[appSource.IndexOf("protected override void OnLaunched(", StringComparison.Ordinal)..];
        var tokensAt = onLaunched.IndexOf("RailSlotTokens.Apply(() => Resources);", StringComparison.Ordinal);
        var navigateAt = onLaunched.IndexOf("frame.Navigate(typeof(MainPage)", StringComparison.Ordinal);
        Assert.True(tokensAt >= 0 && tokensAt < navigateAt);

        var tokensSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "Services", "RailSlotTokens.cs"));
        Assert.Contains("new ResourceDictionary", tokensSource);
        Assert.DoesNotMatch(@"\bSource\s*=|MergedDictionaries\s*\[|resources\[[^\]]+\]\s*=", tokensSource);
        Assert.Contains("resources.MergedDictionaries.Add(overlay);", tokensSource);

        // CalendarPage opts its shelves into whole-slot scrolling; CalendarViews requests the card's logical width (2x at 1080p).
        var calendarPage = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "CalendarPage.xaml.cs"));
        Assert.Contains("rail.SlotLayout = RailSlotLayout.Calendar;", calendarPage);
        var calendarViews = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "Views", "CalendarViews.cs"));
        Assert.Contains("RailSlotLayout.Calendar.CardWidth", calendarViews);
    }
}
