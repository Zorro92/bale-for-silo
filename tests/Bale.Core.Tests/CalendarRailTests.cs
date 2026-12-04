using Bale.Core.Browse;

namespace Bale.Core.Tests;

/// <summary>Calendar's day rows on the Rust rail model (docs/rust-port.md, "Rail model (phase 6: Calendar and For You)").</summary>
public class CalendarRailTests
{
    private static string[] Ids(params int[] numbers) => numbers.Select(number => "e" + number).ToArray();

    [Fact]
    public void DayZonesAreTheDayItself_RT_2()
    {
        Assert.Equal("day:2026-12-03", CalendarFocus.DayZone(new DateOnly(2026, 12, 3)));
        Assert.NotEqual(CalendarFocus.DayZone(new DateOnly(2026, 12, 3)), CalendarFocus.DayZone(new DateOnly(2026, 12, 4)));
    }

    [Fact]
    public void ReturnFindsTheCardByIdInItsRememberedSlot_RT_3()
    {
        var layout = RailSlotLayout.Calendar;
        var memory = new FocusMemory();
        var zone = CalendarFocus.DayZone(new DateOnly(2026, 12, 3));
        memory.RememberRail(zone, "e9", 9, 3, layout, focused: true);

        // The day's events were re-read and two earlier ones are gone: the card is followed by id, in its slot.
        var position = memory.ResolveRail(zone, Ids(0, 1, 2, 3, 4, 5, 6, 9, 10, 11, 12, 13), layout);
        Assert.Equal(new FocusMemoryPosition(7, 3, 4 * layout.Pitch), position);
        Assert.Equal(zone, memory.FocusedZone);
    }

    [Fact]
    public void ReturnToAGoneCardUsesItsIndexHint_RT_3_FR_7()
    {
        var layout = RailSlotLayout.Calendar;
        var memory = new FocusMemory();
        var zone = CalendarFocus.DayZone(new DateOnly(2026, 12, 3));
        memory.RememberRail(zone, "e2", 2, 2, layout, focused: true);

        Assert.Equal(2, memory.ResolveRail(zone, Ids(0, 1, 3, 4), layout)?.Index);
        Assert.Null(memory.ResolveRail(CalendarFocus.DayZone(new DateOnly(2026, 12, 4)), Ids(0, 1), layout));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(13)]
    [InlineData(20)]
    public void DayRowsMoveInWholeSlotsAndEndOnTheLastWholeSlot_FR_8(int count)
    {
        // The 6-slot Calendar layout: 124x186 cards, 144 epx pitch, 58 epx side inset (pinned against Skyline.xaml in
        // RailSlotLayoutTests.CalendarSkylineTokensAndOnLaunchedOverlayMatchComputedLayout).
        var layout = RailSlotLayout.Calendar;
        Assert.Equal((124d, 186d, 144d, 6, 58d), (layout.CardWidth, layout.CardHeight, layout.Pitch, layout.VisibleSlots, layout.SideInset));
        using var rail = new RailModel(layout, count, exploreAll: false);
        Assert.Equal((count - layout.VisibleSlots) * layout.Pitch, rail.FocusAt(count - 1, layout.VisibleSlots - 1));
        Assert.Equal(layout.CanvasWidth + rail.Offset, rail.Extent);
        Assert.Equal(0, rail.Offset % layout.Pitch);
    }

    [Fact]
    public void CalendarDayRowsDrawFromTheRailModelWithPageFocusMemory_PM_Cal_1_RT_1()
    {
        var page = Source("CalendarPage.xaml.cs");
        Assert.Contains("shelf.UseModelView(RailSlotLayout.Calendar)", page);
        Assert.Contains("rail.SuppressEntryRedirect = () => true;", page);
        Assert.Contains("_memory.RememberRail(CalendarFocus.DayZone(day.Date)", page);
        Assert.Contains("_memory.ResolveRail(CalendarFocus.DayZone(day.Date)", page);
        Assert.Contains("rail.PlaceAt(position);", page);
        Assert.Contains("rail.ItemInvoked += OpenCard;", page);
        Assert.DoesNotContain("shelf.Attach()", page);
        Assert.DoesNotContain("rail.SlotLayout", page);
        var xaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-xaml", "CalendarPage.xaml"));
        Assert.Contains("Loading=\"OnRailLoading\"", xaml);
        Assert.DoesNotContain("CardClick=", xaml);
    }

    [Fact]
    public void TheRouterResolvesDayRowEntryFromCalendarFocusMemory_PM_Cal_1()
    {
        var binding = Source("CalendarPage.FocusRouter.cs");
        Assert.Contains("CalendarFocus.DayZone(day.Date)", binding);
        Assert.Contains("Remembered = _memory.ResolveRail(id, ids, RailSlotLayout.Calendar)?.Index", binding);
        Assert.Contains("FocusDay(day, index, bottomAlign)", binding);
    }

    private static string Source(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", path));
}
