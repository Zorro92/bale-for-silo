using Bale.Core.Browse;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Path = Windows.UI.Xaml.Shapes.Path;

namespace Bale.Xbox.Controls;

/// <summary>
/// A media grid's empty state (MediaGridEmptyState; tvOS EmptyStateView.swift). Inert unless Library Browse's no-match
/// state offers Clear filters.
/// </summary>
public sealed partial class EmptyStateView : UserControl
{
    public EmptyStateView()
    {
        InitializeComponent();
    }

    /// <summary>Clear filters was pressed (TVLibraryGridView.swift:293-299).</summary>
    public event Action? ClearFiltersRequested;

    public bool OffersClearFilters => Visibility == Visibility.Visible && ClearFiltersButton.Visibility == Visibility.Visible;

    internal XamlFocusRouter.Binding? RouterAction() =>
        OffersClearFilters ? XamlFocusRouter.Controls("clear-filters", [ClearFiltersButton]) : null;

    internal bool FocusClearFilters() => OffersClearFilters && ClearFiltersButton.Focus(FocusState.Programmatic);

    /// <summary>Shows <paramref name="state"/>, or hides the view for null.</summary>
    public void Show(MediaGridEmptyState? state)
    {
        if (state is null)
        {
            Visibility = Visibility.Collapsed;
            ClearFiltersButton.Visibility = Visibility.Collapsed;
            return;
        }

        foreach (var (icon, path) in Icons())
        {
            path.Visibility = icon == state.Icon ? Visibility.Visible : Visibility.Collapsed;
        }

        Title.Text = state.Title;
        Body.Text = state.Body ?? string.Empty;
        Body.Visibility = state.Body is null ? Visibility.Collapsed : Visibility.Visible;
        ClearFiltersButton.Visibility = state.ClearFilters ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;
    }

    private IEnumerable<(MediaGridEmptyIcon Icon, Path Path)> Icons() =>
    [
        (MediaGridEmptyIcon.Movies, MoviesIcon),
        (MediaGridEmptyIcon.Series, SeriesIcon),
        (MediaGridEmptyIcon.Audiobooks, AudiobooksIcon),
        (MediaGridEmptyIcon.Filter, FilterIcon),
        (MediaGridEmptyIcon.Stack, StackIcon),
        (MediaGridEmptyIcon.Unavailable, UnavailableIcon),
        (MediaGridEmptyIcon.Collections, CollectionsIcon),
        (MediaGridEmptyIcon.History, HistoryIcon),
        (MediaGridEmptyIcon.Watchlist, WatchlistIcon),
        (MediaGridEmptyIcon.Favorites, FavoritesIcon),
    ];

    private void OnClearFiltersClick(object sender, RoutedEventArgs e) => ClearFiltersRequested?.Invoke();
}
