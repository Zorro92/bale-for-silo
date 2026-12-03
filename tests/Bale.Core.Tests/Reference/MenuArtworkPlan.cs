// The C# original, before the Rust port (docs/rust-port.md, "Rail model (phase 1)"), for differential tests only.
using Bale.Core.Browse;

namespace Bale.Core.Tests.Reference;

internal enum MenuArtworkPressure { Normal, High, OverLimit }

internal static class MenuArtworkBudget
{
    public const long Reserve = 1024L * 1024 * 1024;

    public static long Capacity(long limit, MenuArtworkPressure pressure) => pressure switch
    {
        MenuArtworkPressure.OverLimit => 0,
        MenuArtworkPressure.High => Math.Min(limit / 40, Math.Max(0, limit - Reserve)),
        _ => Math.Min(limit / 20, Math.Max(0, limit - Reserve)),
    };

    public static long Headroom(long limit, long usage) => Math.Max(0, Math.Max(0, limit - Reserve) - usage);
}

internal readonly record struct ArtworkSlot(int Row, int Item);
internal readonly record struct ArtworkRow(int Count, int Slots, ArtworkWindow Visible, ArtworkWindow WithEdges);

internal sealed record MenuArtworkPlan(IReadOnlyList<ArtworkSlot> Visible, IReadOnlyList<ArtworkSlot> Prefetch)
{
    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(150);

    public static MenuArtworkPlan For(IReadOnlyList<ArtworkRow> rows, ArtworkSlot? focus)
    {
        var immediate = new List<ArtworkSlot>();
        var prefetch = new List<ArtworkSlot>();
        var shown = new HashSet<ArtworkSlot>();
        void Add(List<ArtworkSlot> target, int row, int begin, int end)
        {
            if (row < 0 || row >= rows.Count) return;
            for (var item = Math.Max(0, begin); item < Math.Min(rows[row].Count, end); item++)
                if (shown.Add(new(row, item))) target.Add(new(row, item));
        }

        if (focus is { } f && f.Row >= 0 && f.Row < rows.Count
            && f.Item >= rows[f.Row].Visible.Start && f.Item < rows[f.Row].Visible.End)
        {
            Add(immediate, f.Row, f.Item, f.Item + 1);
            var window = rows[f.Row].Visible;
            Add(immediate, f.Row, window.Start, window.End);
        }
        for (var row = 0; row < rows.Count; row++)
            Add(immediate, row, rows[row].Visible.Start, rows[row].Visible.End);
        for (var row = 0; row < rows.Count; row++)
            Add(immediate, row, rows[row].WithEdges.Start, rows[row].WithEdges.End);

        if (focus is { } anchor && anchor.Row >= 0 && anchor.Row < rows.Count
            && rows[anchor.Row].Visible.End > rows[anchor.Row].Visible.Start)
        {
            var next = anchor.Row + 1;
            if (next < rows.Count) Add(prefetch, next, 0, rows[next].Slots);
            var end = rows[anchor.Row].WithEdges.End;
            Add(prefetch, anchor.Row, end, end + 2);
            var previous = anchor.Row - 1;
            if (previous >= 0) Add(prefetch, previous, 0, rows[previous].Slots);
        }
        return new(immediate, prefetch);
    }
}
