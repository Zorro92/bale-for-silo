using Bale.Core.Browse;
using Bale.Xbox.Services;

namespace Bale.Xbox.Views;

/// <summary>Restores identities into new row/card models; never retains a view from the dropped tree.</summary>
internal static class BrowseTreeRestore
{
    internal static (int Row, BrowseTileView Card)? Restore(IList<RowView> rows, BrowseTreeView view)
    {
        foreach (var row in rows)
            if (view.RowFocus.TryGetValue(row.Row.Id, out var key)) row.LastFocused = row.Cards.FirstOrDefault(card => card.Key == key);
        if (view.Focus is not { } target || BrowseFocus.Resolve(rows.Select(row => row.Row).ToList(), target) is not { } position)
            return null;
        var focusedRow = rows[position.SectionIndex];
        var card = focusedRow.Cards[position.ItemIndex];
        focusedRow.LastFocused = card;
        return (position.SectionIndex, card);
    }
}
