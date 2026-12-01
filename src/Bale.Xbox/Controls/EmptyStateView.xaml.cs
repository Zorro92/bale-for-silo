using Bale.Core.Browse;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Path = Windows.UI.Xaml.Shapes.Path;

namespace Bale.Xbox.Controls;

/// <summary>
/// A media grid's empty state (MediaGridEmptyState; tvOS EmptyStateView.swift). Inert unless Library Browse's no-match
/// state offers Clear filters, whose vertical moves belong to the page (Up to its controls, never sideways).
/// </summary>
public sealed partial class EmptyStateView : UserControl
{
    public EmptyStateView()
    {
        InitializeComponent();
    }

    /// <summary>Clear filters was pressed (TVLibraryGridView.swift:293-299).</summary>
    public event Action? ClearFiltersRequested;

    /// <summary>Up from Clear filters: the page's controls above.</summary>
    public event Action? UpRequested;

    /// <summary>Right from Clear filters: Library Browse's A–Z rail, as tvOS's focus engine reaches it.</summary>
    public event Action? RightRequested;

    public bool OffersClearFilters => Visibility == Visibility.Visible && ClearFiltersButton.Visibility == Visibility.Visible;

    public bool FocusClearFilters() => OffersClearFilters && ClearFiltersButton.Focus(FocusState.Programmatic);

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

    private void OnClearFiltersPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (MediaGrid.Direction(e.Key))
        {
            case GridDirection.Up:
                e.Handled = true;
                UpRequested?.Invoke();
                break;
            case GridDirection.Right:
                e.Handled = true;
                RightRequested?.Invoke();
                break;
            case GridDirection.Left or GridDirection.Down:
                // The button stands alone: nothing sits beside or below it.
                e.Handled = true;
                break;
        }
    }
}
