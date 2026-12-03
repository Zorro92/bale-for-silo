using Bale.Core.Browse;
using Bale.Core.Layout;

namespace Bale.Core.Tests;

/// <summary>The Rust rail model through its C# wrapper (docs/rust-port.md "Rail model (phase 1)"): no XAML input anywhere.</summary>
public class RailModelTests
{
    private static RailSlotLayout HomeV2Poster => RailSlotLayout.FromTokens(LayoutTokens.Xbox, LayoutTokens.Xbox.Poster);

    [Fact]
    public void RowEndWithTwentyCardsAndExploreAll()
    {
        // The return bug of 0.2.88x: 20 cards + Explore all on Home's poster row, focus at the end.
        var layout = HomeV2Poster;
        using var rail = new RailModel(layout, 20, exploreAll: true);
        Assert.Equal(21, rail.Count);
        Assert.Equal(20, rail.ExploreAllIndex);
        Assert.Equal(2370.5, rail.Extent);
        Assert.Equal(layout.ExtentWidth(21), rail.Extent);
        Assert.Equal(1410.5, rail.MaxOffset);

        for (var i = 1; i <= 19; i++) Assert.Equal(i, rail.Step(1).Index);
        Assert.Equal(19, rail.Focus);
        Assert.Equal(12 * layout.Pitch, rail.Offset);
        Assert.Equal(new RailStep(true, 20, 1410.5), rail.Step(1));
        Assert.Equal(RailStep.Edge, rail.Step(1));
        Assert.Equal((20, 1410.5, 7), (rail.Focus, rail.Offset, rail.Slot));
        // The last card ends on the frame's end, and the extent minus the canvas is exactly the end offset.
        Assert.Equal(layout.FrameEnd, rail.X(20) + rail.CardWidth - rail.Offset);
        Assert.Equal(rail.MaxOffset, rail.Extent - layout.CanvasWidth);
        // Card 19 from Explore all: inside the visible slots, nothing scrolls.
        Assert.Equal(new RailStep(true, 19, 1410.5), rail.Step(-1));

        // The same offsets the C# layout gives (RailSlotLayoutTests.HomeV2EndSlotRequiresTheTrailingInsetAfterReturn).
        Assert.Equal(layout.ScrollOffset(20, 21, 12 * layout.Pitch), rail.OffsetFor(20, 7));
        using var entry = new RailModel(layout, 20, exploreAll: true);
        Assert.Equal(12 * layout.Pitch, entry.FocusAt(19, 7));
        Assert.Equal(1410.5, entry.FocusAt(20, 7));
    }

    [Fact]
    public void EdgeStopsAndIndexZero()
    {
        using var rail = new RailModel(RailSlotLayout.HomePoster, 20, exploreAll: false);
        Assert.Equal(RailStep.Edge, rail.Step(-1));
        Assert.Equal(12 * 108, rail.FocusAt(12, 0));
        Assert.Equal(0, rail.FocusIndex(0));
        using var shortRow = new RailModel(RailSlotLayout.HomePoster, 5, exploreAll: true);
        Assert.Equal(0, shortRow.FocusAt(5, 0));
        Assert.Equal(RailStep.Edge, shortRow.Step(1));
        using var empty = new RailModel(RailSlotLayout.HomePoster, 0, exploreAll: false);
        Assert.Equal(RailStep.Edge, empty.Step(1));
    }

    [Fact]
    public void StepsMatchTheSlotLayoutsScrollRule()
    {
        var random = new Random(41);
        foreach (var layout in RailSlotLayout.XboxPresets.Append(HomeV2Poster))
        {
            for (var run = 0; run < 50; run++)
            {
                var cards = random.Next(0, 30);
                var explore = random.Next(2) == 0;
                var count = cards + (explore ? 1 : 0);
                using var rail = new RailModel(layout, cards, explore);
                var (focus, offset) = (0, 0.0);
                for (var step = 0; step < 80; step++)
                {
                    var direction = random.Next(3) == 0 ? -1 : 1;
                    var next = focus + direction;
                    var result = rail.Step(direction);
                    if (next < 0 || next >= count)
                    {
                        Assert.Equal(RailStep.Edge, result);
                        continue;
                    }
                    offset = layout.ScrollOffset(next, count, offset);
                    focus = next;
                    Assert.Equal(new RailStep(true, focus, offset), result);
                    Assert.InRange(rail.Slot, 0, layout.VisibleSlots - 1);
                }
            }
        }
    }

    [Fact]
    public void CountChangesOnReturnKeepFocusShown()
    {
        using var rail = new RailModel(RailSlotLayout.HomePoster, 20, exploreAll: true);
        Assert.Equal(1404, rail.FocusAt(20, 7));
        rail.SetCount(17, exploreAll: true);
        Assert.Equal((17, 1080.0), (rail.Focus, rail.Offset));
        rail.SetCount(20, exploreAll: true);
        Assert.Equal((17, 1080.0), (rail.Focus, rail.Offset));
        rail.SetCount(3, exploreAll: false);
        Assert.Equal((2, 0.0), (rail.Focus, rail.Offset));
        Assert.Equal(RailSlotLayout.HomePoster.ExtentWidth(3), rail.Extent);
    }

    [Fact]
    public void ExploreAllIsARememberedTarget()
    {
        var layout = RailSlotLayout.HomePoster;
        var cards = Enumerable.Range(0, 20).Select(i => Card($"m{i}")).ToArray();
        var row = new MediaRow("recent", "Recent", "recently_added", false, CardShape.Poster, cards)
        {
            ExploreSource = new SectionBrowseSource("recent", "Recent"),
        };
        Assert.True(row.OffersExploreAll);
        var memory = new FocusMemory();
        memory.NoteInput();
        memory.Remember([row], 0, 20, 7, layout);
        Assert.Equal(BrowseFocus.ExploreAllKey, memory.Zones["recent"].ItemId);

        // Back with the same row, and with a row three cards shorter: Explore all is followed by identity.
        foreach (var count in new[] { 20, 17 })
        {
            var returned = row with { Cards = cards.Take(count).ToArray() };
            var position = memory.ResolveItem(returned, layout);
            Assert.Equal(count, position.Index);
            using var rail = new RailModel(layout, count, exploreAll: true);
            Assert.Equal(position.Offset, rail.FocusAt(position));
            Assert.Equal((count, position.Slot), (rail.Focus, rail.Slot));
        }
    }

    [Fact]
    public void WindowsShowFadeAndLoadAhead()
    {
        using var rail = new RailModel(RailSlotLayout.HomePoster, 20, exploreAll: true);
        rail.FocusAt(10, 3);
        var windows = rail.Windows();
        Assert.Equal(new ArtworkWindow(7, 15), windows.Visible);
        Assert.Equal(new ArtworkWindow(6, 16), windows.OnScreen);
        Assert.Equal(new ArtworkWindow(6, 17), windows.WithEdges);
        Assert.Equal(new ArtworkWindow(17, 19), windows.Prefetch);
        Assert.Equal(11, rail.PoolSize);
        // WithEdges is the window Home's artwork plan uses today.
        Assert.Equal(ArtworkWindow.ForRail(RailSlotLayout.HomePoster, 21, rail.Offset, 960), windows.WithEdges);
        var end = rail.Windows(rail.MaxOffset);
        Assert.Equal(new ArtworkWindow(13, 21), end.Visible);
        Assert.Equal(new ArtworkWindow(21, 21), end.Prefetch);
        for (var offset = 0.0; offset <= rail.MaxOffset; offset += 0.5)
        {
            Assert.InRange(rail.Windows(offset).WithEdges.End - rail.Windows(offset).WithEdges.Start, 0, rail.PoolSize);
        }
    }

    private static MediaCard Card(string id) =>
        new(id, "movie", id, null, null, null, null, null, null, null, null, null, null, [], null, null, null);
}
