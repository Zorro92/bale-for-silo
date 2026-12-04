using Bale.Core.Browse;
using static Bale.Core.Browse.FocusInput;
using static Bale.Core.Browse.FocusMap;

namespace Bale.Core.Tests;

public class CalendarFocusMapTests
{
    internal static FocusMap Map(bool today = false, FocusZone[]? rows = null, int actions = 0) => Calendar(
        new(TopBar, 4) { Selected = 2 }, new(CalendarFilterPills, 3) { Selected = 1, Remembered = 0 },
        new(CalendarDates, 7) { Selected = 4, Remembered = 2 }, new(CalendarPreviousWeek, 1),
        new(CalendarNextWeek, 1), new(CalendarToday, today ? 1 : 0), rows ?? [],
        new(CalendarStateActions, actions) { Remembered = 1 });

    internal static FocusRoute Move(string zone, int item) => new(FocusRouteKind.Move, new FocusAddress(zone, item));

    internal static FocusRoute Route(FocusMap map, string zone, int item, FocusInput key) =>
        FocusRouter.Route(map, new FocusAddress(zone, item), key);

    [Fact]
    public void TopBarFiltersAndDatesUseTheirSelection_PM_Cal_1_TB_2()
    {
        var map = Map();
        Assert.Equal(Move(CalendarFilterPills, 1), FocusRouter.Route(map, null, Open));
        Assert.Equal(Move(CalendarFilterPills, 1), Route(map, TopBar, 2, Down));
        Assert.Equal(Move(CalendarDates, 4), Route(map, CalendarFilterPills, 0, Down));
        Assert.Equal(Move(CalendarFilterPills, 1), Route(map, CalendarDates, 2, Up));
        Assert.Equal(Move(TopBar, 2), Route(map, CalendarFilterPills, 2, Up));
    }

    [Fact]
    public void EnteringDayRowsUsesTheirOwnMemoryAndSkipsEmptyRows_PM_Cal_1()
    {
        var map = Map(rows: [
            new("mon", 0), new("tue", 3) { Remembered = 2 }, new("wed", 0), new("thu", 5) { Remembered = 3 },
        ]);
        Assert.Equal(Move("tue", 2), Route(map, CalendarDates, 4, Down));
        Assert.Equal(Move("thu", 3), Route(map, "tue", 0, Down));
        Assert.Equal(Move("tue", 2), Route(map, "thu", 4, Up));
        Assert.Equal(Move(CalendarDates, 4), Route(map, "tue", 1, Up));
        Assert.Equal(FocusRouteKind.Stop, Route(map, "thu", 4, Down).Kind);
    }

    [Fact]
    public void ADayRowWithoutMemoryEntersOnItsFirstCardAndStopsHorizontally_FR_2_FR_3()
    {
        var map = Map(rows: [new("tue", 2), new("wed", 4) { Remembered = 4 }]);
        Assert.Equal(Move("tue", 0), Route(map, CalendarDates, 6, Down));
        Assert.Equal(Move("wed", 0), Route(map, "tue", 1, Down));
        Assert.Equal(Move("tue", 1), Route(map, "tue", 0, Right));
        Assert.Equal(FocusRouteKind.Stop, Route(map, "tue", 1, Right).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(map, "wed", 0, Left).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(map, CalendarFilterPills, 0, Left).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(map, CalendarFilterPills, 2, Right).Kind);
    }

    [Fact]
    public void EmptyOrErrorActionsEnterAtTheFirstActionAndReturnToTheSelectedDay()
    {
        var map = Map(rows: [new("wed", 0)], actions: 2);
        Assert.Equal(Move(CalendarStateActions, 0), Route(map, CalendarDates, 1, Down));
        Assert.Equal(Move(CalendarDates, 4), Route(map, CalendarStateActions, 1, Up));
        Assert.Equal(FocusRouteKind.Stop, Route(map, CalendarStateActions, 1, Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(Map(), CalendarDates, 4, Down).Kind);
    }

    [Fact]
    public void BackClosesAnOverlayThenReturnsFromTheLandingToHome_BK_1()
    {
        var map = Map(rows: [new("tue", 4)]);
        Assert.Equal(Move(CalendarFilterPills, 1), Route(map, TopBar, 2, Back));
        Assert.Equal(FocusRouteKind.Home, Route(map, CalendarFilterPills, 1, Back).Kind);
        Assert.Equal(FocusRouteKind.Home, Route(map, "tue", 2, Back).Kind);

        var opener = new FocusAddress("tue", 2);
        var menu = new FocusOverlay(new FocusZone("card-menu", 2, Layout: FocusZoneLayout.Vertical)) { ReturnTo = opener };
        var withMenu = map with { Overlay = menu };
        Assert.Equal(new FocusRoute(FocusRouteKind.CloseOverlay, opener), Route(withMenu, "card-menu", 1, Back));
        Assert.Equal(Move("card-menu", 1), Route(withMenu, "card-menu", 0, Down));
        Assert.Equal(FocusRouteKind.Stop, Route(withMenu, "card-menu", 0, Up).Kind);
        Assert.Equal(FocusRouteKind.Stop, Route(withMenu, "card-menu", 1, Down).Kind);
    }
}
