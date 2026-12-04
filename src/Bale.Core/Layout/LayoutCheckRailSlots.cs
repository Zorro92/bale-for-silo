namespace Bale.Core.Layout;

/// <summary>
/// layout-check on a rail-model row: the row's pooled card views carry their model index, in no visual order. Each card is
/// numbered by its slot at the offset the row shows, so a scrolled row compares the same slots as an unscrolled one.
/// </summary>
public static class LayoutCheckRailSlots
{
    /// <summary>
    /// Positions in <paramref name="indices"/> (model indices, -1 for an unbound view) in slot order from the first full
    /// slot: slot = index - round(<paramref name="shownOffset"/> / <paramref name="pitch"/>). The faded card left of the
    /// first slot is dropped, and so is everything after a missing slot (a gap would number later cards one slot off).
    /// </summary>
    public static IReadOnlyList<int> Order(IReadOnlyList<int> indices, double shownOffset, double pitch)
    {
        ArgumentNullException.ThrowIfNull(indices);
        var first = pitch > 0 && double.IsFinite(shownOffset) ? (int)Math.Round(shownOffset / pitch) : 0;
        var bySlot = new SortedDictionary<int, int>();
        for (var position = 0; position < indices.Count; position++)
        {
            var slot = indices[position] - first;
            if (indices[position] >= 0 && slot >= 0) bySlot.TryAdd(slot, position);
        }

        var order = new List<int>(bySlot.Count);
        foreach (var (slot, position) in bySlot)
        {
            if (slot != order.Count) break;
            order.Add(position);
        }
        return order;
    }
}
