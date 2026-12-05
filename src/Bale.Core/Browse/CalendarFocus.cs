namespace Bale.Core.Browse;

/// <summary>The day identity used by Calendar focus memory.</summary>
public static class CalendarFocus
{
    /// <summary>
    /// The focus-memory zone of a day row (behavior-spec RT-2: Calendar keys are day + content id). Invariant ISO date, so a
    /// filter or date change finds the same day's row again.
    /// </summary>
    public static string DayZone(DateOnly date) => "day:" + date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
