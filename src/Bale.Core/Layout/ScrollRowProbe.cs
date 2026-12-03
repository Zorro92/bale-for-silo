using System.Globalization;

namespace Bale.Core.Layout;

/// <summary>
/// Geometry for the debug scroll-row probe (bale-debug.sh scroll-row): parks a row or grid between cards, or walks it
/// one card pitch in small non-animated steps, so the layout v2 edge fade can be checked while the scroller rests
/// off the card grid. Offsets are epx along the scroll axis; a pitch is one card plus its gap (RailSlotLayout.Pitch).
/// </summary>
public static class ScrollRowProbe
{
    public const double MinCards = -4;
    public const double MaxCards = 4;
    public const double MinSlowSeconds = 1;
    public const double MaxSlowSeconds = 60;

    /// <summary>The slow walk's step interval.</summary>
    public static readonly TimeSpan StepInterval = TimeSpan.FromMilliseconds(50);

    public const string Usage =
        "usage: GET /scroll-row, POST /scroll-row?offset=-4..4 (cards from the resting offset), POST /scroll-row?slow=1..60 (seconds for one card), POST /scroll-row?action=reset\n";

    public static bool TryParseCards(string? text, out double cards) =>
        TryParseRange(text, MinCards, MaxCards, out cards);

    public static bool TryParseSlowSeconds(string? text, out double seconds) =>
        TryParseRange(text, MinSlowSeconds, MaxSlowSeconds, out seconds);

    /// <summary>The offset <paramref name="cards"/> pitches from <paramref name="resting"/>, clamped to 0..<paramref name="scrollable"/>.</summary>
    public static double Target(double resting, double cards, double pitch, double scrollable) =>
        Math.Clamp(resting + cards * pitch, 0, Math.Max(0, scrollable));

    /// <summary>How many steps a slow walk of <paramref name="seconds"/> takes (one per <see cref="StepInterval"/>, at least 1).</summary>
    public static int StepCount(double seconds) =>
        Math.Max(1, (int)Math.Round(seconds / StepInterval.TotalSeconds, MidpointRounding.AwayFromZero));

    /// <summary>
    /// The offset after <paramref name="step"/> of <paramref name="steps"/> steps of a walk from <paramref name="start"/>
    /// one pitch forward. The last step lands exactly on the end (clamped to the scroll range).
    /// </summary>
    public static double SlowOffset(double start, double pitch, double scrollable, int step, int steps)
    {
        if (steps <= 0) throw new ArgumentOutOfRangeException(nameof(steps));
        var clampedStep = Math.Clamp(step, 0, steps);
        var offset = clampedStep == steps ? start + pitch : start + pitch * clampedStep / steps;
        return Math.Clamp(offset, 0, Math.Max(0, scrollable));
    }

    /// <summary>The step a walk should show <paramref name="elapsed"/> after it started (timer ticks can arrive late).</summary>
    public static int StepAt(TimeSpan elapsed, double seconds, int steps) =>
        seconds <= 0 ? steps : Math.Clamp((int)Math.Floor(elapsed.TotalSeconds / seconds * steps), 0, steps);

    /// <summary>An offset in cards for reports, e.g. 0.5.</summary>
    public static double InCards(double offset, double pitch) => pitch > 0 ? offset / pitch : 0;

    public static string Number(double value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static bool TryParseRange(string? text, double min, double max, out double value) =>
        double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
        && double.IsFinite(value) && value >= min && value <= max;
}
