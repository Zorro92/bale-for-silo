using Bale.Core.Browse;
using Bale.Core.Layout;

namespace Bale.Core.Tests;

/// <summary>The rail view's pool rules (docs/rust-port.md "Rail model (phase 2)"): what it binds, and which view gets what.</summary>
public class RailRealizationTests
{
    private static RailSlotLayout HomeV2Poster => RailSlotLayout.FromTokens(LayoutTokens.Xbox, LayoutTokens.Xbox.Poster);

    private static bool Covers(ArtworkWindow outer, ArtworkWindow inner) =>
        inner.End <= inner.Start || (outer.Start <= inner.Start && inner.End <= outer.End);

    [Fact]
    public void EveryStepFitsThePoolWithBothEndsShown()
    {
        var random = new Random(7);
        foreach (var layout in RailSlotLayout.XboxPresets.Append(HomeV2Poster))
        {
            for (var run = 0; run < 40; run++)
            {
                var cards = random.Next(0, 30);
                var explore = random.Next(2) == 0;
                using var rail = new RailModel(layout, cards, explore);
                var pool = rail.PoolSize;
                for (var step = 0; step < 60; step++)
                {
                    var before = rail.Windows();
                    var from = rail.Focus;
                    var result = rail.Step(random.Next(3) == 0 ? -1 : 1);
                    if (!result.Moved) continue;
                    var after = rail.Windows();
                    var range = RailRealization.Range(before, after, result.Index, from, pool, rail.Count);
                    Assert.InRange(range.End - range.Start, 0, pool);
                    // Both ends of the slide, the new focus and the old one are bound: nothing pops in or loses focus.
                    Assert.True(Covers(range, after.OnScreen), $"{layout} {range} after {after.OnScreen}");
                    Assert.True(Covers(range, before.OnScreen), $"{layout} {range} before {before.OnScreen}");
                    Assert.InRange(result.Index, range.Start, range.End - 1);
                    Assert.InRange(from, range.Start, range.End - 1);
                }
            }
        }
    }

    [Fact]
    public void RestingRowBindsItsFadedEdgesAndOneAhead()
    {
        using var rail = new RailModel(RailSlotLayout.HomePoster, 20, exploreAll: true);
        rail.FocusAt(10, 3);
        var windows = rail.Windows();
        var range = RailRealization.Range(windows, windows, rail.Focus, -1, rail.PoolSize, rail.Count);
        Assert.Equal(windows.WithEdges, range);
        Assert.Equal(new ArtworkWindow(6, 17), range);
    }

    [Fact]
    public void AJumpAlongTheRowLetsTheOldFocusGo()
    {
        // Continue Watching after playback: the watched title moved to the front, focus follows it there.
        using var rail = new RailModel(RailSlotLayout.HomePoster, 20, exploreAll: false);
        rail.FocusAt(15, 4);
        var before = rail.Windows();
        rail.FocusIndex(0);
        var after = rail.Windows();
        var range = RailRealization.Range(after, after, 0, 15, rail.PoolSize, rail.Count);
        Assert.Equal(0, range.Start);
        Assert.True(Covers(range, after.OnScreen));
        Assert.InRange(range.End - range.Start, 1, rail.PoolSize);
        Assert.DoesNotContain(15, Enumerable.Range(range.Start, range.End - range.Start));
        Assert.NotEqual(before, after);
    }

    [Fact]
    public void EmptyAndShortRows()
    {
        using var empty = new RailModel(RailSlotLayout.HomePoster, 0, exploreAll: false);
        Assert.Equal(new ArtworkWindow(0, 0), RailRealization.Range(empty.Windows(), empty.Windows(), 0, -1, empty.PoolSize, 0));
        using var shortRow = new RailModel(RailSlotLayout.HomePoster, 3, exploreAll: true);
        var windows = shortRow.Windows();
        Assert.Equal(new ArtworkWindow(0, 4), RailRealization.Range(windows, windows, 3, 0, shortRow.PoolSize, 4));
        Assert.Equal(4, shortRow.PoolSize);
    }

    [Fact]
    public void AssignKeepsBoundViewsAndFillsFreeOnes()
    {
        // Views 0-3 show 5-8; the row moved one ahead to 6-9: view 0 (item 5) takes item 9, the rest keep theirs.
        Assert.Equal([9, 6, 7, 8], RailRealization.Assign([5, 6, 7, 8], new ArtworkWindow(6, 10)));
        // Free views (−1) take the remaining items in order; items past the pool are left out.
        Assert.Equal([1, 0, 2, 3], RailRealization.Assign([-1, 0, -1, -1], new ArtworkWindow(0, 4)));
        Assert.Equal([0, 1], RailRealization.Assign([-1, -1], new ArtworkWindow(0, 5)));
        // A shrinking range frees views; a duplicate binding (never expected) is freed too.
        Assert.Equal([-1, 2, -1], RailRealization.Assign([0, 2, 2], new ArtworkWindow(2, 3)));
    }

    [Fact]
    public void AssignIsStableAcrossRandomMoves()
    {
        var random = new Random(3);
        var bound = Enumerable.Repeat(-1, 11).ToArray();
        for (var i = 0; i < 500; i++)
        {
            var start = random.Next(0, 25);
            var range = new ArtworkWindow(start, Math.Min(30, start + random.Next(0, 12)));
            var next = RailRealization.Assign(bound, range);
            var shown = next.Where(item => item >= 0).ToArray();
            Assert.Equal(shown.Length, shown.Distinct().Count());
            Assert.All(shown, item => Assert.InRange(item, range.Start, range.End - 1));
            Assert.Equal(Math.Min(range.End - range.Start, bound.Length), shown.Length);
            for (var view = 0; view < bound.Length; view++)
            {
                if (bound[view] >= range.Start && bound[view] < range.End) Assert.Equal(bound[view], next[view]);
            }
            bound = next;
        }
    }

    [Fact]
    public void SlotOfAWholeSlotOffset()
    {
        var layout = RailSlotLayout.HomePoster;
        Assert.Equal(3, RailRealization.SlotOf(15, 12 * layout.Pitch, layout.Pitch));
        Assert.Equal(0, RailRealization.SlotOf(0, 0, layout.Pitch));
        Assert.Equal(-2, RailRealization.SlotOf(10, 12 * layout.Pitch, layout.Pitch));
        // A restored offset maps back to the same offset through FocusAt.
        using var rail = new RailModel(layout, 20, exploreAll: true);
        var offset = 9 * layout.Pitch;
        Assert.Equal(offset, rail.FocusAt(13, RailRealization.SlotOf(13, offset, layout.Pitch)));
    }
}
