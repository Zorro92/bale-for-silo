using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class LayoutCheckRailSlotsTests
{
    [Fact]
    public void UnscrolledRowKeepsModelOrderWhateverThePoolOrder()
    {
        // Pool order 2, 0, 1, unbound, 3: slots 0..3 are positions 1, 2, 0, 4.
        Assert.Equal([1, 2, 0, 4], LayoutCheckRailSlots.Order([2, 0, 1, -1, 3], shownOffset: 0, pitch: 108.5));
    }

    [Fact]
    public void ScrolledRowStartsAtTheFirstFullSlotAndDropsTheFadedCardOnTheLeft()
    {
        // Offset 1302 = 12 slots of 108.5: index 11 peeks in faded on the left and is not card 1.
        var order = LayoutCheckRailSlots.Order([14, 11, 12, 13, 15], shownOffset: 1302, pitch: 108.5);
        Assert.Equal([2, 3, 0, 4], order);
    }

    [Fact]
    public void AGapEndsTheNumbering()
    {
        Assert.Equal([0, 1], LayoutCheckRailSlots.Order([0, 1, 3, 4], shownOffset: 0, pitch: 100));
        Assert.Empty(LayoutCheckRailSlots.Order([1, 2], shownOffset: 0, pitch: 100));
    }

    [Fact]
    public void AParkedOffsetRoundsToTheNearestSlot()
    {
        // scroll-row offset=0.4 parks 40 px past slot 0: the cards stay numbered from index 0 (and read off-slot).
        Assert.Equal([0, 1], LayoutCheckRailSlots.Order([0, 1], shownOffset: 40, pitch: 100));
        Assert.Equal([1], LayoutCheckRailSlots.Order([0, 1], shownOffset: 60, pitch: 100));
        Assert.Equal([0], LayoutCheckRailSlots.Order([0], shownOffset: double.NaN, pitch: 0));
    }

    [Fact]
    public void TheCollectorNumbersRailModelRowsBySlot()
    {
        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "Services", "DebugServer.LayoutCheck.cs"));
        Assert.Contains("foreach (var container in FirstRowCards(parts.FirstRail))", source);
        Assert.Contains("LayoutCheckRailSlots.Order(indices, view.DebugShownOffset, view.DebugPitch)", source);
    }
}
