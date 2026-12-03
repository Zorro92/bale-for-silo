#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    internal bool RouterIsHome => IsHome;

    internal XamlFocusRouter.Binding? RouterCardOverlay => _cardMenu.RouterOverlay();

    internal FocusAddress? RouterRememberedContent
    {
        get
        {
            if (UsesHomeFocusMemory)
                return StoredHomeTarget() is { } target ? new(RowZone(target.Row), target.Card.Index) : null;
            if (_lastCard is { } last && last.Row >= 0 && last.Row < _rows.Count
                && _rows[last.Row].Cards.IndexOf(last.Card) is var index && index >= 0)
                return new(RowZone(last.Row), index);
            return null;
        }
    }

    private string RowZone(int index) => UsesHomeFocusMemory ? $"row/{_rows[index].Row.Id}" : $"row/{index}";

    internal IEnumerable<XamlFocusRouter.Binding> RouterRows(DependencyObject? source)
    {
        if (ErrorPanel.Visibility == Visibility.Visible)
        {
            yield return XamlFocusRouter.Controls("retry", [RetryButton]);
            yield break;
        }
        if (EmptyPanel.Visibility == Visibility.Visible)
        {
            if (_libraryId is null) yield return XamlFocusRouter.Controls("empty", [RefreshButton]);
            yield break;
        }

        var focusedRow = RowIndexOf(source);
        for (var index = 0; index < _rows.Count; index++)
        {
            var rowIndex = index;
            var row = _rows[index];
            var rail = focusedRow == index ? TreeRailList(index)?.Tag as Rail : null;
            var view = focusedRow == index ? TreeModelView(index) : null;
            var count = UsesHomeFocusMemory ? FocusMemory.ItemCount(row.Row) : row.IsRealized ? row.Cards.Count : row.Row.Cards.Count;
            var zone = new FocusZone(RowZone(index), count, FocusEntryRule.Remembered)
            {
                Remembered = UsesHomeFocusMemory ? StoredRowItem(row).Index
                    : XamlFocusRouter.Index(row.LastFocused is { } last ? row.Cards.IndexOf(last) : -1),
            };

            yield return new XamlFocusRouter.Binding(zone, target => view is not null ? view.IndexAtSource(target) : rail is null ? null
                : XamlFocusRouter.ItemIndex(rail, rail.ItemAtSource(target)),
                (item, sameZone, request) =>
                {
                    if (UsesHomeFocusMemory) RouteStoredHomeFocus(rowIndex, item, rail, view, sameZone, request);
                    else if (sameZone && view is not null)
                        view.RouteTo(item, request.Key == FocusInput.Left ? -1 : request.Key == FocusInput.Right ? 1 : 0, request.Repeat);
                    else if (sameZone && rail is not null) XamlFocusRouter.FocusRail(rail, item, sameZone, request);
                    else FocusRow(rowIndex, () => request.StillCurrent); // realizes waiting rows and restores the saved whole-slot offset
                });
        }

        if (LibraryRefillWarning.Visibility == Visibility.Visible)
            yield return XamlFocusRouter.Controls("library-refill", [LibraryRefillRetryButton]);
    }

    internal void RouterCancelPendingFocus() => _focusVersion++;
}
#endif
