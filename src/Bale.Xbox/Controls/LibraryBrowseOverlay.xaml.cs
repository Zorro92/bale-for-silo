using System.Collections.ObjectModel;
using Bale.Core.Api.Models;
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Controls;

/// <summary>TvLibraryBrowseControls.kt and TvAlphabetRail.kt: modal facets and persistent letter targets.</summary>
public sealed partial class LibraryBrowseOverlay : UserControl
{
    private readonly ObservableCollection<LibraryPanelRow> _rows = [];
    private readonly List<LibraryAlphabetEntry> _letters = new[] { "All", "#" }.Concat(Enumerable.Range('A', 26).Select(c => ((char)c).ToString()))
        .Select((letter, index) => new LibraryAlphabetEntry(letter, index)).ToList();
    private readonly Dictionary<string, Action<LibraryPanelRow>> _updates = [];
    private LibraryCatalogSource? _source;
    private CatalogFilters? _options;
    private LibraryFacetSelection _draft = new();
    private LibraryFacet? _facet;
    private bool _filterPanel;
    private bool _alphabetPanel;
    private bool _available;
    private bool _expanded;
    private bool _preserve;
    private int _panelIndex;

    public LibraryBrowseOverlay()
    {
        InitializeComponent();
        PanelRows.ItemsSource = _rows;
        Alphabet.ItemsSource = _letters;
        VisualStateManager.GoToState(this, "AlphabetCollapsed", false);
    }

    public event Action<LibraryBrowseFilter>? FilterChanged;
    public event Action<bool>? PreserveChanged;
    public event Action<bool>? PanelClosed;
    internal event Action<bool>? AlphabetClosed;
    public event Action<bool>? OpenChanged;
    public event Action? AlphabetWidthChanged;
    public bool IsOpen => Modal.Visibility == Visibility.Visible;
    public bool AlphabetHasFocus => _expanded;
    public double AlphabetWidth => AlphabetScroller.Visibility == Visibility.Visible
        ? (AlphabetScroller.ActualWidth > 0 ? AlphabetScroller.ActualWidth : AlphabetScroller.Width) + AlphabetScroller.Margin.Right
        : 0;

    public void Configure(LibraryCatalogSource source, bool preserve)
    {
        _source = source;
        _preserve = preserve;
        Update();
    }

    public void Update(bool available = true)
    {
        _available = available;
        AlphabetScroller.Visibility = !LayoutV2.Enabled && available && _source?.ShowsAlphabet == true ? Visibility.Visible : Visibility.Collapsed;
        foreach (var letter in _letters) letter.Update(_source?.Query.Filter.NamePrefix);
        if (Alphabet.ItemsPanelRoot is not { } panel) return;
        foreach (var root in panel.Children.OfType<FrameworkElement>())
        {
            if (Rail.FindChild<Control>(root) is { } button) UpdateLetterStates(button);
        }
    }

    internal const string FacetBack = "all-filters";
    internal const string AlphabetBack = "close-alphabet";
    internal bool CanChooseLetter => _available && _source is { IsPersonal: false, IsCollection: false };

    internal bool OpenAlphabet()
    {
        if (!CanChooseLetter || _source is not { } source || IsOpen) return false;
        _alphabetPanel = true;
        _filterPanel = false;
        _facet = null;
        var tokens = LayoutV2.Tokens;
        Panel.Width = tokens.MenuPanelWidth;
        Panel.Height = double.NaN;
        // Below the top bar, which stays drawn above the overlay.
        Panel.Margin = new Thickness(0, tokens.TopBarBottom + tokens.GapSmall, 0, tokens.Platform.Height - tokens.SafeBottom);
        Panel.Padding = new Thickness(tokens.MenuPanelPadding);
        PanelEyebrow.Text = "JUMP TO LETTER";
        PanelTitle.Visibility = PanelDivider.Visibility = Visibility.Collapsed;
        ResetRows();
        var current = source.Query.Filter.NamePrefix switch { "0-9" => "#", { } prefix => prefix, _ => "All" };
        foreach (var letter in _letters)
        {
            Add(letter.Letter, letter.Letter, () =>
            {
                var filter = source.Query.Filter.SelectPrefix(letter.Letter);
                CloseAlphabet(selected: true);
                FilterChanged?.Invoke(filter);
            }, row => row.Update(mark: current == letter.Letter ? "✓" : ""));
        }
        Show(Math.Max(0, _letters.FindIndex(letter => letter.Letter == current)));
        return true;
    }

    internal XamlFocusRouter.Binding? RouterAlphabet() =>
        AlphabetScroller.Visibility == Visibility.Visible && !IsOpen
            ? new(new FocusZone(FocusMap.GridAlphabet, _letters.Count, Layout: FocusZoneLayout.Vertical)
                {
                    Selected = XamlFocusRouter.Index(_letters.FindIndex(letter => letter.Selected)),
                },
                source => RowData<LibraryAlphabetEntry>(source) is { } letter ? XamlFocusRouter.Index(_letters.IndexOf(letter)) : null,
                (index, sameZone, input) => FocusLetter(index, sameZone, () => input.StillCurrent))
            : null;

    public bool FocusAlphabet()
    {
        if (RouterAlphabet() is not { } alphabet) return false;
        FocusLetter(alphabet.Zone.Selected ?? 0, sameZone: false);
        return true;
    }

    private void FocusLetter(int index, bool sameZone, Func<bool>? wanted = null)
    {
        ExpandAlphabet(true);
        if (!sameZone && index == 0) AlphabetScroller.ChangeView(null, 0, null, true);
        FocusRow(Alphabet, _letters[index], () => AlphabetScroller.Visibility == Visibility.Visible && !IsOpen && wanted?.Invoke() != false);
    }

    internal XamlFocusRouter.Binding? RouterPanel() => !IsOpen ? null
        : new(new FocusZone("library-panel", _rows.Count, FocusEntryRule.Named, FocusZoneLayout.Vertical)
            {
                NamedItem = _panelIndex,
                Left = _alphabetPanel ? FocusEdge.Named(AlphabetBack)
                    : _filterPanel && _facet is not null ? FocusEdge.Named(FacetBack) : default,
            },
            source => RowData<LibraryPanelRow>(source) is { } row ? XamlFocusRouter.Index(_rows.IndexOf(row)) : null,
            (index, _, input) => FocusPanel(index, () => input.StillCurrent));

    internal void ReturnToFacets()
    {
        _facet = null;
        BuildFilters();
        FocusPanel(0);
    }

    private void ExpandAlphabet(bool expanded)
    {
        if (_expanded == expanded) return;
        _expanded = expanded;
        VisualStateManager.GoToState(this, expanded ? "AlphabetExpanded" : "AlphabetCollapsed", true);
        Update();
    }

    private void OnAlphabetSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // TvAlphabetRail.kt: the grid yields width throughout the 180ms tween, not in one jump at focus entry.
        if (e.NewSize.Width != e.PreviousSize.Width) AlphabetWidthChanged?.Invoke();
    }

    private void OnLetterLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Control button) UpdateLetterStates(button);
    }

    private void UpdateLetterStates(Control button)
    {
        if (button.DataContext is not LibraryAlphabetEntry letter) return;
        button.ApplyTemplate();
        VisualStateManager.GoToState(button, _expanded ? "Expanded" : "Collapsed", false);
        VisualStateManager.GoToState(button, letter.ShowCollapsedDot ? "DotVisible" : "DotHidden", false);
    }

    private void OnAlphabetFocus(object sender, RoutedEventArgs e) => ExpandAlphabet(true);

    private void OnAlphabetBlur(object sender, RoutedEventArgs e)
    {
        if (!Within(FocusManager.GetFocusedElement() as DependencyObject, Alphabet)) ExpandAlphabet(false);
    }

    private void OnLetterClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || sender is not FrameworkElement { DataContext: LibraryAlphabetEntry letter }) return;
        // Selecting a prefix reloads the grid but never removes/replaces the focused letter node.
        FilterChanged?.Invoke(_source.Query.Filter.SelectPrefix(letter.Letter));
        Update();
    }

    public void OpenSort()
    {
        if (_source is null) return;
        _filterPanel = false;
        _facet = null;
        Panel.Width = 260;
        Panel.Height = double.NaN;
        // TvBrowseSortPanel (a60dac2d0): a series library lists up to 17 sorts, more than the screen
        // holds, so the panel stops 48dp short of the top and bottom and its rows scroll with focus.
        Panel.Margin = new Thickness(0, 48, 0, 48);
        Panel.Padding = new Thickness(10);
        PanelEyebrow.Text = "SORT BY";
        PanelTitle.Visibility = PanelDivider.Visibility = Visibility.Collapsed;
        ResetRows();
        // The shared CatalogSort list for this source; the active sort is always listed, so focus
        // lands on it (TvBrowseSortPanel's currentFocusRequester, tvOS defaultFocus on current).
        var current = _source.Query.Filter.Sort;
        foreach (var sort in _source.SortOptions)
        {
            Add(sort.Field, sort.Label, () =>
            {
                var filter = _source.Query.Filter.SelectSort(sort);
                Close();
                FilterChanged?.Invoke(filter);
            }, row => row.Update(_source.Query.Filter.Sort.Field == sort.Field ? sort.DirectionLabel(_source.Query.Filter.Descending) : "",
                _source.Query.Filter.Sort.Field == sort.Field ? "✓" : ""));
        }
        Show(Math.Max(0, _rows.ToList().FindIndex(row => row.Key == current.Field)));
    }

    public void OpenFilter(CatalogFilters? options)
    {
        if (_source is null) return;
        _options = options;
        _filterPanel = true;
        _draft = _source.Query.Filter.Facets;
        _facet = null;
        Panel.Width = 360;
        Panel.Height = 400;
        Panel.Margin = new Thickness(0);
        Panel.Padding = new Thickness(16);
        BuildFilters();
        Show(0);
    }

    private void BuildFilters()
    {
        if (_source is null) return;
        PanelEyebrow.Text = _facet is null ? "FILTER BY" : "FILTER";
        PanelTitle.Text = _facet?.Title() ?? "Filters";
        PanelTitle.Visibility = PanelDivider.Visibility = Visibility.Visible;
        ResetRows();
        if (_facet is { } facet)
        {
            Add("back", "All filters", () => { _facet = null; BuildFilters(); FocusPanel(0); }, row => row.Update(mark: "‹"));
            Add("clear", $"Clear {facet.Title()}", () => { _draft = _draft.Clear(facet); RefreshRows(); }, row => row.Update(mark: "×", muted: _draft.Selected(facet).Count == 0));
            foreach (var option in facet.Options(_options))
            {
                Add(option.Value, option.Label, () => { _draft = _draft.Toggle(facet, option.Value); RefreshRows(); },
                    row => row.Update(mark: _draft.Selected(facet).Contains(option.Value) ? "●" : "○"));
            }
        }
        else
        {
            foreach (var item in LibraryFacets.For(_source.ControlsMediaType).Where(item => item.Options(_options).Count > 0))
            {
                Add(item.ToString(), item.Title(), () => { _facet = item; BuildFilters(); FocusPanel(0); }, row =>
                {
                    var selected = _draft.Selected(item);
                    var summary = selected.Count switch { 0 => "Any", 1 => item.Options(_options).FirstOrDefault(option => option.Value == selected[0])?.Label ?? selected[0], _ => $"{selected.Count} selected" };
                    row.Update(summary + "  ›");
                });
            }
            Add("all", "All selected filters", () => { _draft = _draft with { MatchAll = true }; RefreshRows(); }, row => row.Update(mark: _draft.MatchAll ? "●" : "○"));
            Add("any", "Any selected filter", () => { _draft = _draft with { MatchAll = false }; RefreshRows(); }, row => row.Update(mark: !_draft.MatchAll ? "●" : "○"));
            if (!_source.IsPersonal && _source.Query.CollectionId is null)
            {
                Add("preserve", "Preserve sort & filters", () => { _preserve = !_preserve; PreserveChanged?.Invoke(_preserve); RefreshRows(); }, row => row.Update(mark: _preserve ? "☑" : "☐"));
            }
            Add("reset", "Reset filters", () => { _draft = new(); RefreshRows(); }, row => row.Update(mark: "↻", muted: !_draft.CanReset));
            Add("done", "Done", CommitAndClose, row => row.Update(mark: "✓"));
        }
    }

    private void Add(string key, string title, Action action, Action<LibraryPanelRow> update)
    {
        var row = new LibraryPanelRow(key, title, action);
        _updates[key] = update;
        update(row);
        _rows.Add(row);
    }

    private void ResetRows()
    {
        _rows.Clear();
        _updates.Clear();
        PanelScroller.ChangeView(null, 0, null, true);
    }

    private void RefreshRows()
    {
        foreach (var row in _rows) _updates[row.Key](row);
    }

    private void Show(int index)
    {
        Modal.Visibility = Visibility.Visible;
        OpenChanged?.Invoke(true);
        FocusPanel(index);
    }

    private void FocusPanel(int index, Func<bool>? wanted = null)
    {
        if (_rows.Count == 0) return;
        _panelIndex = Math.Clamp(index, 0, _rows.Count - 1);
        var row = _rows[_panelIndex];
        FocusRow(PanelRows, row, () => IsOpen && _rows.Contains(row) && wanted?.Invoke() != false);
    }

    private static void FocusRow(ItemsControl list, object item, Func<bool> wanted)
    {
        FocusRetry.Until(list, () =>
        {
            if (!wanted()) return true;
            if (list.ItemsPanelRoot is not { } panel) return false;
            // ContentPresenter projects only as FrameworkElement under Native AOT.
            var root = panel.Children.OfType<FrameworkElement>().FirstOrDefault(child => ReferenceEquals(child.DataContext, item));
            var button = root is Control control ? control : root is not null ? Rail.FindChild<Control>(root) : null;
            if (button?.Focus(FocusState.Programmatic) != true) return false;
            button.StartBringIntoView();
            return true;
        });
    }

    private void OnPanelRowClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: LibraryPanelRow row }) row.Choose();
    }

    private void OnPanelKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Tab) e.Handled = true;
    }

    public bool OnBack()
    {
        if (!IsOpen) return false;
        if (_filterPanel && _facet is not null) ReturnToFacets();
        else if (_filterPanel) CommitAndClose();
        else Close();
        return true;
    }

    private void CommitAndClose()
    {
        if (_source is null) return;
        var filter = _source.Query.Filter.ApplyFacets(_draft);
        Close();
        FilterChanged?.Invoke(filter);
    }

    internal void CloseAlphabet(bool selected = false, bool restore = true)
    {
        _alphabetPanel = false;
        Close(restore: false);
        if (restore) AlphabetClosed?.Invoke(selected);
    }

    public void Close(bool restore = true)
    {
        if (!IsOpen) return;
        if (_alphabetPanel)
        {
            CloseAlphabet(restore: restore);
            return;
        }
        Modal.Visibility = Visibility.Collapsed;
        OpenChanged?.Invoke(false);
        if (restore) PanelClosed?.Invoke(_filterPanel);
    }

    private static T? RowData<T>(DependencyObject? element) where T : class
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is FrameworkElement { DataContext: T row }) return row;
        return null;
    }

    private static bool Within(DependencyObject? element, DependencyObject ancestor)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node)) if (node == ancestor) return true;
        return false;
    }
}
