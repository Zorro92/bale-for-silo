namespace Bale.Core.Browse;

/// <summary>
/// Which items a rail view binds to its fixed pool of card views (ui-spec §6.7 rule 10, docs/rust-port.md "Rail model
/// (phase 2)"), and which view gets which item. Pure: the view (Bale.Xbox Controls/RailView) asks
/// <see cref="RailModel.Windows"/> for the windows and applies the result; nothing here reads XAML.
/// </summary>
public static class RailRealization
{
    /// <summary>
    /// The items to bind while the row moves from <paramref name="from"/> to <paramref name="to"/> (the same windows for a
    /// placement without animation). Always bound: what shows at the destination, the item gaining focus
    /// (<paramref name="focus"/>) and the item losing it (<paramref name="keep"/>, −1 for none) while the pool can hold it too, so
    /// focus never sits on a view that is rebound during a step. Then what shows at the start (cards that slide out during the animation), then the destination's
    /// faded edges and one ahead (<see cref="RailWindows.WithEdges"/>), as far as <paramref name="pool"/> views reach; the
    /// side farthest from what must show is dropped first.
    /// </summary>
    public static ArtworkWindow Range(RailWindows from, RailWindows to, int focus, int keep, int pool, int count)
    {
        if (count <= 0 || pool <= 0) return new(0, 0);
        var required = Union(Clamp(to.OnScreen, count), Point(focus, count));
        // The item losing focus stays bound while the pool allows (a jump far along the row lets it go).
        if (keep >= 0 && Union(required, Point(keep, count)) is var kept && kept.End - kept.Start <= pool) required = kept;
        var wanted = Union(Union(required, Clamp(from.OnScreen, count)), Clamp(to.WithEdges, count));
        var (start, end) = (wanted.Start, wanted.End);
        // Over the pool: trim the end that reaches farther beyond what must show, never into it.
        while (end - start > pool)
        {
            var before = required.Start - start;
            var after = end - required.End;
            if (before <= 0 && after <= 0) break;
            if (after >= before) end--;
            else start++;
        }
        return new(start, end);
    }

    /// <summary>
    /// The item each pool view shows next (−1: none), given what each shows now (<paramref name="bound"/>): a view already
    /// showing an item in <paramref name="range"/> keeps it (no rebind, no new template), the others take the rest in order.
    /// Items that find no free view are left out (the range is never larger than the pool when it comes from <see cref="Range"/>).
    /// </summary>
    public static int[] Assign(IReadOnlyList<int> bound, ArtworkWindow range)
    {
        var next = new int[bound.Count];
        var taken = new HashSet<int>();
        for (var i = 0; i < bound.Count; i++)
        {
            var item = bound[i];
            next[i] = item >= range.Start && item < range.End && taken.Add(item) ? item : -1;
        }
        var free = 0;
        for (var item = range.Start; item < range.End; item++)
        {
            if (taken.Contains(item)) continue;
            while (free < next.Length && next[free] >= 0) free++;
            if (free == next.Length) break;
            next[free] = item;
            taken.Add(item);
        }
        return next;
    }

    /// <summary>The slot <paramref name="index"/> shows in at a whole-slot <paramref name="offset"/> (may be outside 0 … visible − 1).</summary>
    public static int SlotOf(int index, double offset, double pitch) =>
        pitch > 0 ? index - (int)Math.Round(offset / pitch, MidpointRounding.AwayFromZero) : index;

    private static ArtworkWindow Point(int index, int count) =>
        index >= 0 && index < count ? new(index, index + 1) : new(0, 0);

    private static ArtworkWindow Clamp(ArtworkWindow window, int count)
    {
        var start = Math.Clamp(window.Start, 0, count);
        return new(start, Math.Clamp(window.End, start, count));
    }

    private static ArtworkWindow Union(ArtworkWindow a, ArtworkWindow b)
    {
        if (a.End <= a.Start) return b;
        if (b.End <= b.Start) return a;
        return new(Math.Min(a.Start, b.Start), Math.Max(a.End, b.End));
    }
}
