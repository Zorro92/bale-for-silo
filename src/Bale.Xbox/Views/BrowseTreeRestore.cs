using Bale.Core.Browse;
using Bale.Xbox.Services;

namespace Bale.Xbox.Views;

/// <summary>
/// Restores identities into new row/card models; never retains a view from the dropped tree. A row Home has not built
/// yet keeps its remembered card's key until it is built; the focused row is always built.
/// </summary>
internal static class BrowseTreeRestore
{
    /// <summary>
    /// The return target and each row's remembered card as they stand now: taken when the page starts leaving, so focus
    /// moving while the page goes (its rows collapse, a row loses focus) cannot change what Back returns to.
    /// </summary>
    internal static BrowseFocusSnapshot Snapshot(IList<RowView> rows, (int Row, BrowseTileView Card)? last)
    {
        var rowFocus = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in rows)
            if ((row.LastFocused?.Key ?? row.PendingFocusKey) is { } key) rowFocus[row.Row.Id] = key;
        BrowseReturnTarget? target = null;
        if (last is { } focused && focused.Row >= 0 && focused.Row < rows.Count)
        {
            var row = rows[focused.Row];
            target = new(row.Row.Id, focused.Card.Key, focused.Row, row.Cards.IndexOf(focused.Card));
            // The focused card is its row's remembered card, whatever the row's own memory says.
            rowFocus[row.Row.Id] = focused.Card.Key;
        }
        return new(target, rowFocus);
    }

    internal static (int Row, BrowseTileView Card)? Restore(IList<RowView> rows, BrowseTreeView view)
    {
        foreach (var row in rows)
        {
            if (view.RowFocus.TryGetValue(row.Row.Id, out var key))
            {
                if (row.IsRealized) row.LastFocused = row.Cards.FirstOrDefault(card => card.Key == key);
                else row.PendingFocusKey = key;
            }
        }
        if (view.Focus is not { } target || BrowseFocus.Resolve(rows.Select(row => row.Row).ToList(), target) is not { } position)
            return null;
        var focusedRow = rows[position.SectionIndex];
        focusedRow.Realize();
        var card = focusedRow.Cards[position.ItemIndex];
        focusedRow.LastFocused = card;
        return (position.SectionIndex, card);
    }
}

/// <summary>What Back returns to: the remembered card and each row's remembered card key (row id → key).</summary>
internal sealed record BrowseFocusSnapshot(BrowseReturnTarget? Focus, IReadOnlyDictionary<string, string> RowFocus);
