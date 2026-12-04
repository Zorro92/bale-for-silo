using Bale.Core.Browse;
using static Bale.Core.Browse.FocusInput;
using static Bale.Core.Browse.FocusMap;
using static Bale.Core.Tests.CalendarFocusMapTests;

namespace Bale.Core.Tests;

/// <summary>PM-Cal-2 and FR-3: the week strip's named edges connect its stops in order without wrapping.</summary>
public class CalendarWeekStripTests
{
    [Theory]
    [InlineData(CalendarDates, 0, Left, CalendarPreviousWeek, 0)]
    [InlineData(CalendarPreviousWeek, 0, Right, CalendarDates, 0)]
    [InlineData(CalendarDates, 6, Right, CalendarNextWeek, 0)]
    [InlineData(CalendarNextWeek, 0, Left, CalendarDates, 6)]
    [InlineData(CalendarDates, 0, Right, CalendarDates, 1)]
    [InlineData(CalendarDates, 3, Left, CalendarDates, 2)]
    [InlineData(CalendarDates, 5, Right, CalendarDates, 6)]
    [InlineData(CalendarNextWeek, 0, Right, CalendarToday, 0)]
    [InlineData(CalendarToday, 0, Left, CalendarNextWeek, 0)]
    public void TheStripKeepsItsStopsInOrder_PM_Cal_2(string from, int item, FocusInput input, string to, int target) =>
        Assert.Equal(Move(to, target), Route(Map(today: true), from, item, input));

    [Theory]
    [InlineData(CalendarPreviousWeek, 0, Left, true)]
    [InlineData(CalendarNextWeek, 0, Right, false)]
    [InlineData(CalendarToday, 0, Right, true)]
    [InlineData(CalendarDates, 9, Right, true)]
    public void TheStripStopsAtItsEnds_FR_3(string zone, int item, FocusInput input, bool today) =>
        Assert.Equal(FocusRouteKind.Stop, Route(Map(today), zone, item, input).Kind);

    [Theory]
    [InlineData(CalendarPreviousWeek)]
    [InlineData(CalendarDates)]
    [InlineData(CalendarNextWeek)]
    [InlineData(CalendarToday)]
    public void AllStripStopsHaveTheSameVerticalNeighbors_FR_1(string zone)
    {
        var map = Map(today: true, rows: [new("tue", 3) { Remembered = 1 }]);
        Assert.Equal(Move(CalendarFilterPills, 1), Route(map, zone, 0, Up));
        Assert.Equal(Move("tue", 1), Route(map, zone, 0, Down));
    }

    [Fact]
    public void TheShellRoutesCalendarWithoutAPageKeyHandler()
    {
        var shell = Source("ShellPage.FocusRouter.cs");
        Assert.Contains("ContentFrame.Content is BrowsePage or CalendarPage", shell);
        Assert.Contains("XamlFocusRouter.Apply(map, bindings, source, input, overlay,", shell);
        Assert.Contains("calendar?.RouterCardOverlay", shell);
        Assert.DoesNotContain("PreviewKeyDown", Source("CalendarPage.xaml.cs"));
        Assert.DoesNotContain("PreviewKeyDown", Source("CalendarPage.FocusRouter.cs"));
    }

    private static string Source(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", path));
}
