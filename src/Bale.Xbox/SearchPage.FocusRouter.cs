using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

/// <summary>Search on the shared focus router: PM-Search-1, BK-4 and RT-1…RT-7 (behavior-spec §5–§7).</summary>
public sealed partial class SearchPage
{
    // RT-1: written as focus moves, never read back from the screen when the page leaves.
    private readonly SearchFocus _focus = new();

    internal XamlFocusRouter.Binding? RouterCardOverlay => _cardMenu.RouterOverlay();

    internal (FocusMap Map, IReadOnlyList<XamlFocusRouter.Binding> Bindings) RouterMap(
        XamlFocusRouter.Binding topBar, DependencyObject? source)
    {
        // Focus alone never opens the keyboard: the query box takes programmatic focus
        // (PreventKeyboardDisplayOnProgrammaticFocus in XAML); Clear keeps the keyboard focus visual.
        var field = XamlFocusRouter.Controls(FocusMap.SearchField, [QueryBox, ClearButton],
            focus: control => control.Focus(ReferenceEquals(control, QueryBox) ? FocusState.Programmatic : FocusState.Keyboard));
        var filters = XamlFocusRouter.RailZone(FocusMap.SearchFilters, _filterRail,
            selected: _filterViews.FirstOrDefault(view => view.Selected));
        var people = XamlFocusRouter.RailZone(FocusMap.SearchPeople, _peopleRail);
        people = people with
        {
            Zone = people.Zone with
            {
                Count = PeopleSection.Visibility == Visibility.Visible ? people.Zone.Count : 0,
                Remembered = _focus.ResolvePerson(_peopleViews.Select(view => view.Person.Id).ToArray()),
            },
        };
        var results = XamlFocusRouter.GridZone(FocusMap.SearchResults, _results, _focus.ResolveResult(ResultIds()));
        results = results with { Move = (index, _, input) => FocusResultAt(index, () => input.StillCurrent) };
        var retry = RetryButton.Visibility == Visibility.Visible && EmptyState.Visibility == Visibility.Visible
            ? XamlFocusRouter.Controls(FocusMap.SearchRetry, [RetryButton]) : null;

        var map = FocusMap.Search(topBar.Zone, field.Zone, filters.Zone, people.Zone, results.Zone, retry?.Zone,
            people.Locate(source) is not null ? ResultBelowFocusedPerson() : null);
        List<XamlFocusRouter.Binding> bindings = [topBar, field, filters, people, results];
        if (retry is not null) bindings.Add(retry);
        return (map, bindings);
    }

    /// <summary>
    /// Left/Right inside the query box belong to its caret: the router may only take Right from the end of the text
    /// (to Clear). A Core map has no caret, so this stays in the view.
    /// </summary>
    internal bool RouterLeavesToTextBox(DependencyObject? source, XamlFocusRouter.Input input)
    {
        if (!input.Horizontal || !XamlFocusRouter.Within(source, QueryBox)) return false;
        return input.Key == FocusInput.Left || ClearButton.Visibility != Visibility.Visible
            || QueryBox.SelectionLength != 0 || QueryBox.SelectionStart < QueryBox.Text.Length;
    }

    internal void RouterCancelPendingFocus() => _results.CancelFocus();

    private string[] ResultIds() => _cards.Select(view => view.Card.ContentId).ToArray();

    /// <summary>TvSearchScreen.kt leaves people → grid spatially: the first-row card beneath the focused portrait.</summary>
    private int? ResultBelowFocusedPerson()
    {
        if (_cards.Count == 0 || FocusManager.GetFocusedElement() is not FrameworkElement focused) return null;
        var x = focused.TransformToVisual(Results).TransformPoint(new Point(focused.ActualWidth / 2, 0)).X;
        var target = _results.Containers()
            .Where(container => container.Content is CardView view && _cards.IndexOf(view) is var index && index >= 0 && index < _results.Columns)
            .OrderBy(container => Math.Abs(container.TransformToVisual(Results)
                .TransformPoint(new Point(container.ActualWidth / 2, 0)).X - x))
            .FirstOrDefault();
        return target?.Content is CardView card ? _cards.IndexOf(card) : 0;
    }

    private void NoteFieldFocus(object sender, RoutedEventArgs e) => _focus.NoteZone(FocusMap.SearchField);

    private void NoteFiltersFocus(object sender, RoutedEventArgs e) => _focus.NoteZone(FocusMap.SearchFilters);

    private void NoteRetryFocus() => _focus.NoteZone(FocusMap.SearchRetry);
}
