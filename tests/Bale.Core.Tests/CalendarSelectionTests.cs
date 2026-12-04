using Bale.Core.Browse;

namespace Bale.Core.Tests;

/// <summary>behavior-spec PM-Cal-3 (tvOS): Select on a day, and the selected day following the focused card.</summary>
public class CalendarSelectionTests
{
    private static readonly DateOnly Monday = new(2026, 10, 26);

    private static CalendarWeek Week(params int[] daysWithEvents) => new(Monday,
        Enumerable.Range(0, 7).Select(index => new CalendarDay(Monday.AddDays(index),
            daysWithEvents.Contains(index)
                ? [new CalendarItem("e" + index, "episode", "Series", null, "series", 1, 1, null, null, false, [], null)]
                : [])).ToArray());

    [Fact]
    public void SelectOnADayWithEventsFocusesItsFirstCard_PM_Cal_3() =>
        Assert.Equal(2,
            CalendarFocus.SelectDay(Week(2, 5), 2));

    [Fact]
    public void SelectOnAnEmptyDayFocusesTheNextDayWithEvents_PM_Cal_3() =>
        Assert.Equal(5,
            CalendarFocus.SelectDay(Week(1, 5), 3));

    [Fact]
    public void SelectWithNoLaterEventsKeepsFocusOnTheDay_PM_Cal_3()
    {
        Assert.Null(CalendarFocus.SelectDay(Week(1), 4));
        Assert.Null(CalendarFocus.SelectDay(Week(), 0));
        Assert.Null(CalendarFocus.SelectDay(Week(1), -1));
    }

    [Fact]
    public void FocusingACardSelectsItsDay_PM_Cal_3()
    {
        var week = Week(1, 4);
        Assert.Equal(Monday.AddDays(4), CalendarFocus.SelectedDayForCard(week, 4, Monday.AddDays(1)));
        Assert.Null(CalendarFocus.SelectedDayForCard(week, 4, Monday.AddDays(4)));
        Assert.Null(CalendarFocus.SelectedDayForCard(week, 9, Monday));
    }

    [Fact]
    public void ThePageSelectsWithoutMovingFocus_PM_Cal_3()
    {
        var page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "CalendarPage.xaml.cs"));
        Assert.Contains("CalendarFocus.SelectDay(_week, _days.IndexOf(day)) is { } dayIndex", page);
        Assert.Contains("FocusDay(_days[dayIndex], cardIndex: 0);", page);
        Assert.Contains("SelectDayOf(day);", page);
        var select = page[page.IndexOf("private void SelectDayOf(", StringComparison.Ordinal)..];
        select = select[..select.IndexOf("\n    }\n", StringComparison.Ordinal)];
        Assert.DoesNotContain("Focus(", select);
        Assert.DoesNotContain("ChangeView", select);
        // The strip's entry is the selected day, so Up from a row lands on the card's day.
        var binding = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "CalendarPage.FocusRouter.cs"));
        Assert.Contains("selected: _days.FirstOrDefault(day => day.Date == _selectedDay)", binding);
    }
}
