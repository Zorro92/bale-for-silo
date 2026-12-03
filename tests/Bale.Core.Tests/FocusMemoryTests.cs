using Bale.Core.Browse;

namespace Bale.Core.Tests;

public class FocusMemoryTests
{
    private static readonly RailSlotLayout Slots = RailSlotLayout.HomeLandscape;

    [Fact]
    public void EntryUsesTheFirstRowIncludingOneThatArrivesBeforeInput()
    {
        var memory = new FocusMemory();
        var recent = Row("recent", Card("a"));
        var progress = Row("progress", Card("b"));
        Assert.Null(memory.ResolveZone([]));
        Assert.Equal(0, memory.ResolveZone([recent]));
        memory.Remember([recent], 0, 0, 0, Slots);

        Assert.Equal(0, memory.ResolveZone([progress, recent]));
        Assert.Equal(new FocusMemoryPosition(0, 0, 0), memory.ResolveItem(progress, Slots));
        memory.NoteInput();
        Assert.Equal(1, memory.ResolveZone([progress, recent]));
    }

    [Fact]
    public void BackFollowsTheCardAndRowByIdentityAndKeepsItsSlot()
    {
        var memory = new FocusMemory();
        var a = Card("a");
        var b = Card("b");
        var c = Card("c");
        var d = Card("d");
        var e = Card("e");
        var f = Card("f");
        var recent = Row("recent", a, b, c, d, e, f);
        var other = Row("other", c, a);
        memory.NoteInput();
        memory.Remember([recent, other], 1, 1, 1, Slots);
        memory.Remember([recent, other], 0, 2, 2, Slots);

        // Detail is open while the rows and the focused card move.
        var reordered = recent with { Cards = [a, b, d, e, c, f] };
        var returned = new[] { Row("new", b), other, reordered };
        Assert.Equal(2, memory.ResolveZone(returned));
        Assert.Equal(new FocusMemoryPosition(4, 2, 2 * Slots.Pitch), memory.ResolveItem(reordered, Slots));
        Assert.Equal(new FocusMemoryPosition(1, 1, 0), memory.ResolveItem(other, Slots));
        Assert.Equal(new FocusMemoryItem("c", 2, 2), memory.Zones["recent"]);
    }

    [Fact]
    public void RemovedItemUsesItsOldIndexClampedToTheEnd()
    {
        var memory = new FocusMemory();
        var recent = Row("recent", Card("a"), Card("b"), Card("c"), Card("d"));
        memory.NoteInput();
        memory.Remember([recent], 0, 2, 2, Slots);
        var shorter = recent with { Cards = [recent.Cards[0], recent.Cards[1], recent.Cards[3]] };
        Assert.Equal(new FocusMemoryPosition(2, 2, 0), memory.ResolveItem(shorter, Slots));
        Assert.Equal(new FocusMemoryPosition(1, 1, 0), memory.ResolveItem(shorter with { Cards = shorter.Cards.Take(2).ToArray() }, Slots));
    }

    [Fact]
    public void RemovedRowUsesTheClosestSurvivingRowBelowThenAbove()
    {
        var memory = new FocusMemory();
        var a = Row("a", Card("a"));
        var b = Row("b", Card("a"), Card("b"));
        var c = Row("c", Card("c"));
        var d = Row("d", Card("b"), Card("d"));
        memory.NoteInput();
        memory.Remember([a, b, c, d], 1, 1, 1, Slots);

        Assert.Equal(0, memory.ResolveZone([d, a]));
        Assert.Equal(new FocusMemoryPosition(0, 0, 0), memory.ResolveItem(d, Slots));
        Assert.Equal(0, memory.ResolveZone([a]));
        memory.Remember([a], 0, 0, 0, Slots);
        Assert.DoesNotContain("b", memory.Zones.Keys);
    }

    [Fact]
    public void RemovedRowUsesTheLatestOrderThatStillContainedIt()
    {
        var memory = new FocusMemory();
        var a = Row("a", Card("a"));
        var b = Row("b", Card("b"));
        var c = Row("c", Card("c"));
        memory.NoteInput();
        memory.Remember([a, b, c], 0, 0, 0, Slots);
        memory.ObserveRows([a, c, b]);
        memory.ObserveRows([b, c]);
        Assert.Equal(1, memory.ResolveZone([b, c]));
    }

    [Fact]
    public void PlaybackReturnFollowsTheSeriesWhenItsNextEpisodeMovesToTheFront()
    {
        var memory = new FocusMemory();
        var before = Row("progress", Card("a"), Card("b"), Card("c"), Card("d"), Card("e"),
            Card("s1") with { Type = "episode", SeriesId = "s" }) with { SectionType = "continue_watching" };
        memory.NoteInput();
        memory.Remember([before], 0, 5, 3, Slots);
        Assert.Equal(2 * Slots.Pitch, memory.ResolveItem(before, Slots).Offset);
        Assert.Equal("s1", memory.Zones["progress"].ItemId);

        var next = before.Cards[5] with { ContentId = "s2" };
        var after = before with { Cards = [next, .. before.Cards.Take(5)] };
        Assert.Equal(new FocusMemoryPosition(0, 0, 0), memory.ResolveItem(after, Slots));
        memory.Remember([after], 0, 0, 0, Slots);
        Assert.Equal("s2", memory.Zones["progress"].ItemId);
    }

    [Fact]
    public void BackTwiceAndTabSwitchLeaveTheHomeEntryMemoryAvailable()
    {
        var home = new FocusMemory();
        var otherPage = new FocusMemory();
        var cards = Row("shared", Card("a"), Card("b"));
        home.NoteInput();
        home.Remember([cards], 0, 1, 1, Slots);

        // The other page uses the same row ID, including if it was pushed twice from Home.
        otherPage.NoteInput();
        otherPage.Remember([cards], 0, 0, 0, Slots);
        Assert.Equal(0, otherPage.ResolveItem(cards, Slots).Index);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(0, home.ResolveZone([cards]));
            var restored = home.ResolveItem(cards, Slots);
            Assert.Equal(1, restored.Index);
            home.Remember([cards], 0, restored.Index, restored.Slot, Slots);
        }
    }

    [Fact]
    public void DeduplicatedCardsAndExploreAllUseTheRenderedIndices()
    {
        var memory = new FocusMemory();
        var row = Row("recent", Card("a"), Card("a"), Card("b")) with { ExploreSource = new("recent", "Recent") };
        memory.Remember([row], 0, 2, 2, Slots);
        var after = row with { Cards = [.. row.Cards, Card("c")] };

        Assert.Equal(3, FocusMemory.ItemCount(row));
        Assert.Equal(BrowseFocus.ExploreAllKey, memory.Zones["recent"].ItemId);
        Assert.Equal(3, memory.ResolveItem(after, Slots).Index);
    }

    private static MediaRow Row(string id, params MediaCard[] cards) =>
        new(id, id, "recently_added", false, CardShape.Landscape, cards);

    private static MediaCard Card(string id) =>
        new(id, "movie", id, null, null, null, null, null, null, null, null, null, null, [], null, null, null);
}
