using Bale.Core.Browse;
using Bale.Core.Detail;

namespace Bale.Core.Tests;

public sealed class EpisodeSeasonWindowTests
{
    [Fact]
    public void PM_Series_3_And_4_CrossFromS3E1ToS2LastAndBack_AndStopAtTheSeriesEnds()
    {
        int[] counts = [1, 4, 5, 6];
        using var rail = new RailModel(RailSlotLayout.HomeLandscape, counts.Sum(), exploreAll: false);
        var s3e1 = EpisodeSeasonWindow.Cards(counts, 3)!.Value.Start.Value;
        rail.FocusAt(s3e1, 1);
        var left = rail.Step(-1);
        Assert.Equal(EpisodeSeasonWindow.Cards(counts, 2)!.Value.End.Value - 1, left.Index);
        Assert.Equal(2, EpisodeSeasonWindow.SeasonAt(counts, left.Index));
        Assert.Equal(s3e1, rail.Step(1).Index);
        Assert.Equal(3, EpisodeSeasonWindow.SeasonAt(counts, rail.Focus));
        rail.FocusIndex(0);
        Assert.Equal(0, EpisodeSeasonWindow.SeasonAt(counts, rail.Focus)); // Specials first.
        Assert.Equal(RailStep.Edge, rail.Step(-1));
        rail.FocusIndex(rail.Count - 1);
        Assert.Equal(RailStep.Edge, rail.Step(1));
    }

    [Fact]
    public void PM_Series_6_And_FR_11_WaitAtTheHoleAndKeepTheSlotWhenTheSeasonArrives()
    {
        var window = EpisodeSeasonWindow.Plan([5, -1, 8, 8, -1, -1], 2);
        Assert.Equal(new EpisodeSeasonWindow(0, 5, 2, 4), window);
        Assert.Equal(1, window.FetchLeft);
        Assert.Equal(4, window.FetchRight);

        var layout = RailSlotLayout.HomeLandscape;
        using var rail = new RailModel(layout, 16, exploreAll: false);
        rail.FocusAt(0, 0);
        Assert.Equal(RailStep.Edge, rail.Step(-1));
        var oldX = rail.X(rail.Focus) - rail.Offset;
        var oldOffset = rail.Offset;

        window = EpisodeSeasonWindow.Plan([5, 5, 8, 8, -1, -1], 2);
        Assert.Equal(0, window.LoadedFirst);
        var sameEpisode = EpisodeSeasonWindow.Cards([5, 5, 8, 8], 2)!.Value.Start.Value;
        rail.SetCount(26, exploreAll: false);
        rail.FocusAt(sameEpisode, 0);
        Assert.Equal(oldX, rail.X(rail.Focus) - rail.Offset);
        Assert.Equal(oldOffset + EpisodeSeasonWindow.OffsetDelta(0, sameEpisode, layout.Pitch), rail.Offset);
        Assert.Equal(sameEpisode - 1, rail.Step(-1).Index);
    }

    [Fact]
    public void PM_Series_6_WindowEvictsBeyondFiveAndSkipsLoadedEmptySeasons()
    {
        int[] counts = [3, 3, 3, 0, 3, 3, 3, -1];
        Assert.Equal(new EpisodeSeasonWindow(0, 5, 0, 5), EpisodeSeasonWindow.Plan(counts, 1));
        var moved = EpisodeSeasonWindow.Plan(counts, 5);
        Assert.Equal(new EpisodeSeasonWindow(3, 8, 3, 7), moved);
        Assert.False(moved.Wants(2));
        Assert.Null(moved.FetchLeft);
        Assert.Equal(7, moved.FetchRight);
        Assert.Equal(1, EpisodeSeasonWindow.SeasonAt(counts.AsSpan(3, 4), 0));
    }
}
