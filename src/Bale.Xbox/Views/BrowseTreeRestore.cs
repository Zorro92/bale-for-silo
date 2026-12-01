using Bale.Core.Browse;
using Bale.Xbox.Services;

namespace Bale.Xbox.Views;

/// <summary>
/// Restores identities into new row/card models; never retains a view from the dropped tree. A row Home has not built
/// yet keeps its remembered card's key until it is built; the focused row is always built.
/// </summary>
internal static class BrowseTreeRestore
{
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
