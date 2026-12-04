namespace Bale.Core.Browse;

/// <summary>PM-Cal-3 selection and the day-row identity used by Calendar's focus memory.</summary>
public static class CalendarFocus
{
    /// <summary>
    /// The focus-memory zone of a day row (behavior-spec RT-2: Calendar keys are day + content id). Invariant ISO date, so a
    /// filter or week change finds the same day's row again.
    /// </summary>
    public static string DayZone(DateOnly date) => "day:" + date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Select on day <paramref name="dayIndex"/> (behavior-spec PM-Cal-3, tvOS): that day's first card, else the first card of
    /// the next day with events in the shown week. Null: no later day has events, so focus stays on the day.
    /// </summary>
    public static int? SelectDay(CalendarWeek week, int dayIndex)
    {
        if (dayIndex < 0) return null;
        for (var index = dayIndex; index < week.Days.Count; index++)
        {
            if (week.Days[index].Items.Count > 0) return index;
        }

        return null;
    }

    /// <summary>
    /// PM-Cal-3: the selected day follows the focused card. The day to select when a card of day <paramref name="dayIndex"/>
    /// takes focus; null when it is already selected or out of the week (nothing changes, focus never moves).
    /// </summary>
    public static DateOnly? SelectedDayForCard(CalendarWeek week, int dayIndex, DateOnly selected) =>
        dayIndex >= 0 && dayIndex < week.Days.Count && week.Days[dayIndex].Date != selected ? week.Days[dayIndex].Date : null;
}
