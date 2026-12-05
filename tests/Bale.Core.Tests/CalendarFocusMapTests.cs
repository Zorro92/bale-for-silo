using Bale.Core.Browse;
using static Bale.Core.Browse.FocusInput;
using static Bale.Core.Browse.FocusMap;

namespace Bale.Core.Tests;

public class CalendarFocusMapTests
{
    private const string Header = "calendar-header";
    private const string Day = "day";
    private const int Center = CalendarDayViewState.StripCenter;

    private static FocusMap Map(int cards = 0, int retry = 0) => Calendar(
        new(TopBar, 4) { Selected = 2 }, new(Header, 2),
        new(CalendarDates, CalendarDayViewState.StripCount, FocusEntryRule.Selected) { Selected = Center },
        new(Day, cards, Layout: FocusZoneLayout.Grid, Columns: 4),
        new(CalendarStateActions, retry));

    private static FocusRoute Move(string zone, int item) => new(FocusRouteKind.Move, new FocusAddress(zone, item));

    private static FocusRoute Route(FocusMap map, string zone, int item, FocusInput key) =>
        FocusRouter.Route(map, new FocusAddress(zone, item), key);

    [Fact]
    public void BarEntersTheSelectedDayAndHeaderMovesInBothDirections()
    {
        var map = Map();
        Assert.Equal(Move(CalendarDates, Center), FocusRouter.Route(map, null, Open));
        Assert.Equal(Move(CalendarDates, Center), Route(map, TopBar, 2, Down));
        Assert.Equal(Move(CalendarDates, Center), Route(map, Header, 1, Down));
        Assert.Equal(Move(Header, 0), Route(map, CalendarDates, Center, Up));
        Assert.Equal(Move(Header, 1), Route(map, Header, 0, Right));
        Assert.Equal(Move(Header, 0), Route(map, Header, 1, Left));
        Assert.Equal(Move(TopBar, 2), Route(map, Header, 1, Up));
        Assert.Equal(Move(CalendarDates, Center - 1), Route(map, CalendarDates, Center, Left));
        Assert.Equal(Move(CalendarDates, Center + 1), Route(map, CalendarDates, Center, Right));
    }

    [Fact]
    public void DayGridEntersAtItsFirstCardAndUsesGridEdges()
    {
        var map = Map(cards: 6);
        Assert.Equal(Move(Day, 0), Route(map, CalendarDates, Center, Down));
        Assert.Equal(Move(Day, 5), Route(map, Day, 3, Down));
        Assert.Equal(Move(Day, 1), Route(map, Day, 5, Up));
        Assert.Equal(Move(CalendarDates, Center), Route(map, Day, 3, Up));
        Assert.Equal(FocusRouteKind.Stop, Route(map, Day, 5, Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(map, Day, 3, Right).Kind);
    }

    [Fact]
    public void EmptyDayStopsOnTheStripAndAnErrorOffersRetry()
    {
        Assert.Equal(FocusRouteKind.Stop, Route(Map(), CalendarDates, Center, Down).Kind);
        var map = Map(retry: 1);
        Assert.Equal(Move(CalendarStateActions, 0), Route(map, CalendarDates, Center, Down));
        Assert.Equal(Move(CalendarDates, Center), Route(map, CalendarStateActions, 0, Up));
    }

    [Fact]
    public void BackClosesAnOverlayOrReturnsFromGridToStripThenHome()
    {
        var map = Map(cards: 4) with { BackZone = CalendarDates };
        Assert.Equal(Move(CalendarDates, Center), Route(map, TopBar, 2, Back));
        Assert.Equal(Move(CalendarDates, Center), Route(map, Day, 2, Back));
        Assert.Equal(FocusRouteKind.Home, Route(map, CalendarDates, Center, Back).Kind);

        var opener = new FocusAddress(Day, 2);
        var menu = new FocusOverlay(new FocusZone("card-menu", 2, Layout: FocusZoneLayout.Vertical)) { ReturnTo = opener };
        var withMenu = map with { Overlay = menu };
        Assert.Equal(new FocusRoute(FocusRouteKind.CloseOverlay, opener), Route(withMenu, "card-menu", 1, Back));
        Assert.Equal(Move("card-menu", 1), Route(withMenu, "card-menu", 0, Down));
        Assert.Equal(FocusRouteKind.Stop, Route(withMenu, "card-menu", 0, Up).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(withMenu, "card-menu", 1, Down).Kind);
    }
}
