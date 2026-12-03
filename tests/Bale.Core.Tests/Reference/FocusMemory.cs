// The C# original, before the Rust port (docs/rust-port.md, "Rail model (phase 1)"), for differential tests only.
using Bale.Core.Browse;

namespace Bale.Core.Tests.Reference;

internal sealed record FocusMemoryItem(string ItemId, int IndexHint, int SlotHint, string? ProgressKey = null);
internal readonly record struct FocusMemoryPosition(int Index, int Slot, double Offset);

/// <summary>Focus for one landing page entry. Holds only identities and hints, independent of its visual tree.</summary>
internal sealed class FocusMemory
{
    private readonly Dictionary<string, FocusMemoryItem> _zones = new(StringComparer.Ordinal);
    private string[] _rowOrder = [];

    public string? FocusedZone { get; private set; }
    public IReadOnlyDictionary<string, FocusMemoryItem> Zones => _zones;
    public bool HasInput { get; private set; }

    public void NoteInput() => HasInput = true;

    /// <summary>Call after a viewer move or an explicit restore takes focus.</summary>
    public void Remember(IReadOnlyList<MediaRow> rows, int rowIndex, int itemIndex, int slot, RailSlotLayout layout)
    {
        var row = rows[rowIndex];
        var item = Items(row).ElementAt(itemIndex);
        FocusedZone = row.Id;
        _zones[row.Id] = new(item.Id, itemIndex, Math.Clamp(slot, 0, layout.VisibleSlots - 1), item.ProgressKey);
        _rowOrder = rows.Select(visible => visible.Id).ToArray();
        foreach (var id in _zones.Keys.ToArray())
            if (Array.IndexOf(_rowOrder, id) < 0) _zones.Remove(id);
    }

    /// <summary>Keep the latest order containing the focused row for the neighbour rule.</summary>
    public void ObserveRows(IReadOnlyList<MediaRow> rows)
    {
        if (FocusedZone is { } id && IndexOf(rows, id) >= 0)
            _rowOrder = rows.Select(row => row.Id).ToArray();
    }

    /// <summary>Index in the supplied visible rows, or null for an empty page.</summary>
    public int? ResolveZone(IReadOnlyList<MediaRow> rows)
    {
        if (rows.Count == 0) return null;
        if (FocusedZone is null || !HasInput) return 0;

        var index = IndexOf(rows, FocusedZone);
        if (index >= 0) return index;

        // Use the old ordering to find the nearest surviving row below, then above. A new
        // feed with none of those neighbours falls back to the same position in its order.
        var previous = Array.IndexOf(_rowOrder, FocusedZone);
        for (var i = previous + 1; i < _rowOrder.Length; i++)
            if (IndexOf(rows, _rowOrder[i]) is var below && below >= 0) return below;
        for (var i = previous - 1; i >= 0; i--)
            if (IndexOf(rows, _rowOrder[i]) is var above && above >= 0) return above;
        return Math.Clamp(previous, 0, rows.Count - 1);
    }

    public static int ItemCount(MediaRow row) => Items(row).Count();

    public FocusMemoryPosition ResolveItem(MediaRow row, RailSlotLayout layout)
    {
        var items = Items(row).ToArray();
        if (!_zones.TryGetValue(row.Id, out var memory) || items.Length == 0) return default;
        var index = Array.FindIndex(items, item => item.Id == memory.ItemId);
        if (index < 0 && memory.ProgressKey is { } progressKey)
            index = Array.FindIndex(items, item => item.ProgressKey == progressKey);
        if (index < 0) index = Math.Clamp(memory.IndexHint, 0, items.Length - 1);

        var slot = Math.Min(memory.SlotHint, layout.VisibleSlots - 1);
        var first = Math.Clamp(index - slot, 0, Math.Max(0, items.Length - layout.VisibleSlots));
        return new(index, index - first, first * layout.Pitch);
    }

    private static int IndexOf(IReadOnlyList<MediaRow> rows, string id)
    {
        for (var i = 0; i < rows.Count; i++)
            if (rows[i].Id == id) return i;
        return -1;
    }

    private static IEnumerable<(string Id, string? ProgressKey)> Items(MediaRow row)
    {
        foreach (var card in row.Cards.DistinctBy(card => BrowseFocus.CardKey(row, card)))
        {
            var key = BrowseFocus.CardKey(row, card);
            yield return (card.ContentId, key == card.ContentId ? null : key);
        }
        if (row.OffersExploreAll) yield return (BrowseFocus.ExploreAllKey, null);
    }
}
