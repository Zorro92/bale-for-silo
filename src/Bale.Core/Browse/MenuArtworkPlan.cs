using Bale.Core.Native;

namespace Bale.Core.Browse;

public enum MenuArtworkPressure { Normal, High, OverLimit }

public static class MenuArtworkBudget
{
    public const long Reserve = 1024L * 1024 * 1024;

    /// <summary>5 % of the limit (2.5 % under pressure), never into <see cref="Reserve"/>; 0 over the limit (Rust: rail/artwork.rs).</summary>
    public static long Capacity(long limit, MenuArtworkPressure pressure) => BaleCoreRail.bale_core_rail_artwork_capacity(limit, pressure switch
    {
        MenuArtworkPressure.OverLimit => 2,
        MenuArtworkPressure.High => 1,
        _ => 0,
    });

    public static long Headroom(long limit, long usage) => BaleCoreRail.bale_core_rail_artwork_headroom(limit, usage);
}

public readonly record struct ArtworkSlot(int Row, int Item);
public readonly record struct ArtworkRow(int Count, int Slots, ArtworkWindow Visible, ArtworkWindow WithEdges);

public sealed record MenuArtworkPlan(IReadOnlyList<ArtworkSlot> Visible, IReadOnlyList<ArtworkSlot> Prefetch)
{
    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(150);

    /// <summary>ui-spec §B.5 rule 6's load order for the rows' geometry (Rust: rail/artwork.rs).</summary>
    public static unsafe MenuArtworkPlan For(IReadOnlyList<ArtworkRow> rows, ArtworkSlot? focus)
    {
        var native = new NativeArtworkRow[rows.Count];
        long capacity = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            native[i] = new()
            {
                Count = row.Count,
                Slots = row.Slots,
                Visible = NativeWindow.From(row.Visible),
                WithEdges = NativeWindow.From(row.WithEdges),
            };
            capacity += Math.Max(0, row.Count);
        }

        // Each slot is listed once, and a row lists only items below its count.
        var size = (int)Math.Min(capacity, int.MaxValue);
        var visible = new NativeSlot[size];
        var prefetch = new NativeSlot[size];
        int visibleLength, prefetchLength;
        var anchor = focus is { } f ? new NativeSlot { Row = f.Row, Item = f.Item } : default;
        fixed (NativeArtworkRow* rowsPointer = native)
        fixed (NativeSlot* visiblePointer = visible)
        fixed (NativeSlot* prefetchPointer = prefetch)
        {
            if (BaleCoreRail.bale_core_rail_artwork_plan(rowsPointer, native.Length, focus is null ? (byte)0 : (byte)1, anchor,
                    visiblePointer, &visibleLength, prefetchPointer, &prefetchLength, size) == 0)
            {
                throw new BaleCoreException("menu artwork plan failed");
            }
        }
        return new(Slots(visible, visibleLength), Slots(prefetch, prefetchLength));
    }

    private static ArtworkSlot[] Slots(NativeSlot[] slots, int length)
    {
        var result = new ArtworkSlot[length];
        for (var i = 0; i < length; i++) result[i] = new(slots[i].Row, slots[i].Item);
        return result;
    }
}
