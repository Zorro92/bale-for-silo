using Bale.Core.Browse;

namespace Bale.Core.Tests;

/// <summary>behavior-spec PM-Cal-2: the week strip's edges lead to the week arrows; FR-3: no wrap.</summary>
public class CalendarWeekStripTests
{
    private static CalendarStripTarget? Move(CalendarStripStop from, int day, int step, bool today = false) =>
        CalendarFocus.MoveInWeekStrip(from, day, step, dayCount: 7, todayShown: today);

    [Fact]
    public void LeftOnTheFirstDayGoesToThePreviousWeekButton_PM_Cal_2() =>
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.PreviousWeek), Move(CalendarStripStop.Day, 0, -1));

    [Fact]
    public void RightOnTheLastDayGoesToTheNextWeekButton_PM_Cal_2() =>
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.NextWeek), Move(CalendarStripStop.Day, 6, 1));

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(3, -1, 2)]
    [InlineData(5, 1, 6)]
    public void DaysStepWithinTheWeek_PM_Cal_2(int day, int step, int expected) =>
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.Day, expected), Move(CalendarStripStop.Day, day, step));

    [Fact]
    public void TheArrowsLeadBackToTheirEdgeDay_PM_Cal_2()
    {
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.Day, 0), Move(CalendarStripStop.PreviousWeek, -1, 1));
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.Day, 6), Move(CalendarStripStop.NextWeek, -1, -1));
    }

    [Fact]
    public void TheStripStopsAtItsEnds_FR_3()
    {
        Assert.Null(Move(CalendarStripStop.PreviousWeek, -1, -1));
        Assert.Null(Move(CalendarStripStop.NextWeek, -1, 1, today: false));
        Assert.Null(Move(CalendarStripStop.Today, -1, 1, today: true));
        Assert.Null(Move(CalendarStripStop.Day, 9, 1));
    }

    [Fact]
    public void TodayFollowsTheNextWeekButtonOnlyWhenShown()
    {
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.Today), Move(CalendarStripStop.NextWeek, -1, 1, today: true));
        Assert.Equal(new CalendarStripTarget(CalendarStripStop.NextWeek), Move(CalendarStripStop.Today, -1, -1, today: true));
    }

    [Fact]
    public void ThePageDecidesStripMovesBeforeTheDatesRailOrTheFrameRouter_PM_Cal_2()
    {
        var page = Source("CalendarPage.xaml.cs");
        // The page's tunnelling handler sees the key first and handles every strip key, days included.
        Assert.Contains("PreviewKeyDown += OnPreviewKeyDown;", page);
        Assert.Contains("CalendarFocus.MoveInWeekStrip(stop, dayIndex, step, _days.Count, TodayButton.Visibility == Visibility.Visible)", page);
        Assert.DoesNotContain("IsWithin(source, WeekDates))\n        {\n            return;", page);
        Assert.DoesNotContain("EdgeReached", page);
        // The frame's focus router (App's tunnelling pass) routes only Detail and Browse landings; Calendar's keys reach the page.
        var router = Source("Services/XamlFocusRouter.cs");
        Assert.Contains("frame.Content is DetailPage || frame.Content is ShellPage { RoutesLandingFocus: true }", router);
        Assert.Contains("internal bool RoutesLandingFocus => ContentFrame.Content is BrowsePage;", Source("ShellPage.FocusRouter.cs"));
    }

    private static string Source(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", path));
}
