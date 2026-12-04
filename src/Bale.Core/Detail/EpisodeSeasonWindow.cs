using Bale.Core.Native;

namespace Bale.Core.Detail;

/// <summary>PM-Series-3/4/6. Season positions are in feed order, with Specials first.</summary>
public readonly record struct EpisodeSeasonWindow(int First, int End, int LoadedFirst, int LoadedEnd)
{
    public bool Wants(int season) => season >= First && season < End;
    public int? FetchLeft => LoadedFirst > First ? LoadedFirst - 1 : null;
    public int? FetchRight => LoadedEnd < End ? LoadedEnd : null;

    /// <param name="counts">The count per season, or -1 for a season that hasn't loaded.</param>
    /// <param name="shown">The position of the shown season in the feed.</param>
    public static unsafe EpisodeSeasonWindow Plan(ReadOnlySpan<int> counts, int shown)
    {
        int* bounds = stackalloc int[4];
        fixed (int* data = counts)
            BaleCoreRail.bale_core_rail_season_window(data, counts.Length, shown, bounds);
        return new(bounds[0], bounds[1], bounds[2], bounds[3]);
    }

    /// <summary>Episode indexes within the contiguous loaded run, excluding skeleton slots.</summary>
    public static unsafe Range? Cards(ReadOnlySpan<int> loadedCounts, int season)
    {
        int* bounds = stackalloc int[2];
        fixed (int* data = loadedCounts)
            return BaleCoreRail.bale_core_rail_season_cards(data, loadedCounts.Length, season, bounds) != 0
                ? new Range(bounds[0], bounds[1]) : null;
    }

    public static unsafe int SeasonAt(ReadOnlySpan<int> loadedCounts, int index)
    {
        fixed (int* data = loadedCounts)
            return BaleCoreRail.bale_core_rail_season_at(data, loadedCounts.Length, index);
    }

    public static double OffsetDelta(int oldIndex, int newIndex, double pitch) =>
        BaleCoreRail.bale_core_rail_season_offset_delta(oldIndex, newIndex, pitch);
}
