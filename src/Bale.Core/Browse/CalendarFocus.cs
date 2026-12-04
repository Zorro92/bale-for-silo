namespace Bale.Core.Browse;

public enum CalendarFocusRegion
{
    TopBar,
    Filters,
    WeekStrip,
    DayRow,
    StateActions,
}

public enum CalendarFocusEntry
{
    Selected,
    First,
    Remembered,
}

public sealed record CalendarFocusTarget(CalendarFocusRegion Region, CalendarFocusEntry Entry, int DayIndex = -1);

/// <summary>A stop in the week strip's one horizontal line: previous-week arrow, the seven days, next-week arrow, Today.</summary>
public enum CalendarStripStop
{
    PreviousWeek,
    Day,
    NextWeek,
    Today,
}

public readonly record struct CalendarStripTarget(CalendarStripStop Stop, int DayIndex = -1);

/// <summary>
/// Calendar deliberately follows Apple TV's CalendarFilterBar.swift, CalendarWeekStrip.swift and
/// CalendarDayShelf.swift (silo-apple PR #527), not Android TV's geometric focus. Between shelves,
/// Bale keeps each Rail's remembered card rather than resetting every shelf to its first card.
/// </summary>
public static class CalendarFocus
{
    /// <summary>Only the destination row is chosen here; its Rail owns remembered-item entry.</summary>
    public static CalendarFocusTarget? Move(CalendarWeek week, CalendarFocusRegion from, int step, int dayIndex = -1) => (from, step) switch
    {
        (CalendarFocusRegion.TopBar, 1) => new(CalendarFocusRegion.Filters, CalendarFocusEntry.Selected),
        (CalendarFocusRegion.Filters, -1) => new(CalendarFocusRegion.TopBar, CalendarFocusEntry.Selected),
        (CalendarFocusRegion.Filters, 1) => new(CalendarFocusRegion.WeekStrip, CalendarFocusEntry.Selected),
        (CalendarFocusRegion.WeekStrip, -1) => new(CalendarFocusRegion.Filters, CalendarFocusEntry.Selected),
        (CalendarFocusRegion.WeekStrip, 1) => FirstDay(week),
        (CalendarFocusRegion.DayRow, -1 or 1) => AdjacentDay(week, dayIndex, step),
        (CalendarFocusRegion.StateActions, -1) => new(CalendarFocusRegion.WeekStrip, CalendarFocusEntry.Selected),
        _ => null,
    };

    /// <summary>
    /// The focus-memory zone of a day row (behavior-spec RT-2: Calendar keys are day + content id). Invariant ISO date, so a
    /// filter or week change finds the same day's row again.
    /// </summary>
    public static string DayZone(DateOnly date) => "day:" + date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Left (-1) / Right (+1) along the week strip (behavior-spec PM-Cal-2): days step within the week; Left on the first day
    /// goes to the previous-week arrow and Right on the last to the next-week arrow; the arrows lead back to their edge day;
    /// Today (shown only off the current week) follows the next-week arrow. Null: stop (FR-3, no wrap).
    /// </summary>
    public static CalendarStripTarget? MoveInWeekStrip(CalendarStripStop from, int dayIndex, int step, int dayCount, bool todayShown)
    {
        if (step is not (-1 or 1) || dayCount <= 0) return null;
        return from switch
        {
            CalendarStripStop.Day when dayIndex < 0 || dayIndex >= dayCount => null,
            CalendarStripStop.Day when dayIndex + step < 0 => new(CalendarStripStop.PreviousWeek),
            CalendarStripStop.Day when dayIndex + step >= dayCount => new(CalendarStripStop.NextWeek),
            CalendarStripStop.Day => new(CalendarStripStop.Day, dayIndex + step),
            CalendarStripStop.PreviousWeek when step > 0 => new(CalendarStripStop.Day, 0),
            CalendarStripStop.NextWeek when step < 0 => new(CalendarStripStop.Day, dayCount - 1),
            CalendarStripStop.NextWeek when todayShown => new(CalendarStripStop.Today),
            CalendarStripStop.Today when step < 0 => new(CalendarStripStop.NextWeek),
            _ => null,
        };
    }

    /// <summary>
    /// Select on day <paramref name="dayIndex"/> (behavior-spec PM-Cal-3, tvOS): that day's first card, else the first card of
    /// the next day with events in the shown week. Null: no later day has events, so focus stays on the day.
    /// </summary>
    public static CalendarFocusTarget? SelectDay(CalendarWeek week, int dayIndex)
    {
        if (dayIndex < 0) return null;
        for (var index = dayIndex; index < week.Days.Count; index++)
        {
            if (week.Days[index].Items.Count > 0) return new(CalendarFocusRegion.DayRow, CalendarFocusEntry.First, index);
        }

        return null;
    }

    /// <summary>
    /// PM-Cal-3: the selected day follows the focused card. The day to select when a card of day <paramref name="dayIndex"/>
    /// takes focus; null when it is already selected or out of the week (nothing changes, focus never moves).
    /// </summary>
    public static DateOnly? SelectedDayForCard(CalendarWeek week, int dayIndex, DateOnly selected) =>
        dayIndex >= 0 && dayIndex < week.Days.Count && week.Days[dayIndex].Date != selected ? week.Days[dayIndex].Date : null;

    private static CalendarFocusTarget FirstDay(CalendarWeek week)
    {
        for (var index = 0; index < week.Days.Count; index++)
        {
            if (week.Days[index].Items.Count > 0)
            {
                return new(CalendarFocusRegion.DayRow, CalendarFocusEntry.First, index);
            }
        }

        return new(CalendarFocusRegion.StateActions, CalendarFocusEntry.First);
    }

    private static CalendarFocusTarget? AdjacentDay(CalendarWeek week, int dayIndex, int step)
    {
        if (dayIndex < 0 || dayIndex >= week.Days.Count)
        {
            return null;
        }

        var index = dayIndex + step;
        while (index >= 0 && index < week.Days.Count && week.Days[index].Items.Count == 0)
        {
            index += step;
        }

        if (index < 0)
        {
            return new(CalendarFocusRegion.WeekStrip, CalendarFocusEntry.Selected);
        }

        return index < week.Days.Count ? new(CalendarFocusRegion.DayRow, CalendarFocusEntry.Remembered, index) : null;
    }
}
