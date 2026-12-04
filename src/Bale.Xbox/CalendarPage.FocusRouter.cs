using Bale.Core.Browse;
using Bale.Xbox.Services;
using Windows.UI.Xaml;

namespace Bale.Xbox;

public sealed partial class CalendarPage
{
    internal XamlFocusRouter.Binding? RouterCardOverlay => _cardMenu.RouterOverlay();

    internal (FocusMap Map, IReadOnlyList<XamlFocusRouter.Binding> Bindings) RouterMap(
        XamlFocusRouter.Binding topBar, DependencyObject? source)
    {
        var filters = XamlFocusRouter.RailZone(FocusMap.CalendarFilterPills, _filterRail,
            selected: _filters.First(view => view.Filter == _filter));
        var dates = XamlFocusRouter.RailZone(FocusMap.CalendarDates, _dateRail,
            selected: _days.FirstOrDefault(day => day.Date == _selectedDay));
        var previous = XamlFocusRouter.Controls(FocusMap.CalendarPreviousWeek, [PreviousWeekButton]);
        var next = XamlFocusRouter.Controls(FocusMap.CalendarNextWeek, [NextWeekButton]);
        var today = XamlFocusRouter.Controls(FocusMap.CalendarToday, [TodayButton]);
        var rows = RouterDayRows(source).ToArray();
        var actions = !_loading && StatePanel.Visibility == Visibility.Visible && MessagePanel.Visibility == Visibility.Visible
            ? XamlFocusRouter.RailZone(FocusMap.CalendarStateActions, _actionRail)
            : null;
        var map = FocusMap.Calendar(topBar.Zone, filters.Zone, dates.Zone, previous.Zone, next.Zone, today.Zone,
            rows.Select(row => row.Zone), actions?.Zone);
        List<XamlFocusRouter.Binding> bindings = [topBar, filters, previous, dates, next, today, .. rows];
        if (actions is not null) bindings.Add(actions);
        return (map, bindings);
    }

    private IEnumerable<XamlFocusRouter.Binding> RouterDayRows(DependencyObject? source)
    {
        if (DayShelves.Visibility != Visibility.Visible) yield break;
        var bottomAlign = IsWithin(source, DayShelves);
        foreach (var day in _days.Where(day => day.Cards.Count > 0))
        {
            var id = CalendarFocus.DayZone(day.Date);
            var rail = bottomAlign ? ShelfView(day) : null;
            var ids = day.Cards.Select(card => card.Item.ContentId).ToArray();
            var zone = new FocusZone(id, ids.Length, FocusEntryRule.Remembered)
            {
                Remembered = _memory.ResolveRail(id, ids, RailSlotLayout.Calendar)?.Index,
            };

            yield return new XamlFocusRouter.Binding(zone, railSource => rail?.IndexAtSource(railSource),
                (index, sameZone, input) =>
                {
                    if (sameZone && rail is not null && input.Horizontal)
                        rail.RouteTo(index, input.Key == FocusInput.Left ? -1 : 1, input.Repeat);
                    else
                        FocusDay(day, index, bottomAlign);
                });
        }
    }

    // A held Up can move between day rows. Leaving the shelves or the week controls takes a fresh press.
    internal bool RouterAllowsMove(DependencyObject? source, FocusAddress target, XamlFocusRouter.Input input) =>
        input.Key != FocusInput.Up || !input.Repeat
        || !(IsWithin(source, Controls) || target.ZoneId == FocusMap.CalendarDates && IsWithin(source, DayShelves));

    internal void RouterCancelPendingFocus()
    {
        _entryPending = false;
        _returning = false;
        _returnTarget = null;
        _focusVersion++;
    }
}
