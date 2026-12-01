namespace Bale.Core.Browse;

/// <summary>The icon an empty media grid shows: tvOS's SF Symbol, drawn with a Material path on Xbox.</summary>
public enum MediaGridEmptyIcon
{
    /// <summary>film.stack (TVLibraryGridView.swift:304; PersonDetailView.swift:419).</summary>
    Movies,
    /// <summary>tv (TVLibraryGridView.swift:302).</summary>
    Series,
    /// <summary>book.closed (TVLibraryGridView.swift:303).</summary>
    Audiobooks,
    /// <summary>line.3.horizontal.decrease.circle (TVLibraryGridView.swift:276).</summary>
    Filter,
    /// <summary>square.stack.3d.up.fill (SectionCatalogView.swift:42; CollectionsView.swift:806).</summary>
    Stack,
    /// <summary>rectangle.stack.badge.minus (SectionCatalogView.swift:26).</summary>
    Unavailable,
    /// <summary>square.stack (TVLibraryCollectionsView.swift:145).</summary>
    Collections,
    /// <summary>clock (HistoryView.swift:25).</summary>
    History,
    /// <summary>bookmark (WatchlistView.swift:87).</summary>
    Watchlist,
    /// <summary>heart (FavoritesView.swift:449).</summary>
    Favorites,
}

/// <summary>
/// An empty media grid as tvOS draws it (Components/EmptyStateView.swift:26-47): a dimmed icon, a title and an optional
/// body, centred. Library Browse's no-match state adds a centred Clear filters button (TVLibraryGridView.swift:273-289).
/// The copy is tvOS's English (Localizable.xcstrings); the empty Favorites media kinds use FavoritesView.swift:594-615.
/// </summary>
public sealed record MediaGridEmptyState(MediaGridEmptyIcon Icon, string Title, string? Body = null, bool ClearFilters = false)
{
    private const string FavoritesBody = "Add favorites from any detail page and they will appear here.";

    /// <summary>library.empty / library.emptyBody, with the library type's icon (TVLibraryGridView.swift:267-272,301-305).</summary>
    public static MediaGridEmptyState Library(string? mediaScope) => new(mediaScope?.Trim().ToLowerInvariant() switch
    {
        "series" => MediaGridEmptyIcon.Series,
        "audiobook" or "audiobooks" => MediaGridEmptyIcon.Audiobooks,
        _ => MediaGridEmptyIcon.Movies,
    }, "This library is empty", "There is nothing in this library yet.");

    /// <summary>library.noMatches with library.clearFilters (TVLibraryGridView.swift:273-289).</summary>
    public static MediaGridEmptyState LibraryNoMatches { get; } = new(MediaGridEmptyIcon.Filter, "No titles match your filters", ClearFilters: true);

    /// <summary>A filtered collection or saved list (Bale's Android Sort/Filter controls): the same copy, the controls keep Clear.</summary>
    public static MediaGridEmptyState NoMatches { get; } = new(MediaGridEmptyIcon.Filter, "No titles match your filters");

    /// <summary>collections.emptyItemsTitle / emptyItemsBody (CollectionsView.swift:804-809).</summary>
    public static MediaGridEmptyState Collection { get; } = new(MediaGridEmptyIcon.Stack, "Collection is empty",
        "This collection does not have any items yet.");

    /// <summary>rowPage.empty / emptyBody (SectionCatalogView.swift:40-45).</summary>
    public static MediaGridEmptyState Row { get; } = new(MediaGridEmptyIcon.Stack, "Nothing here yet",
        "This row does not have any items right now.");

    /// <summary>rowPage.unavailable / unavailableBody (SectionCatalogView.swift:24-29).</summary>
    public static MediaGridEmptyState RowUnavailable { get; } = new(MediaGridEmptyIcon.Unavailable, "Row unavailable",
        "This row is no longer available.");

    /// <summary>personal.history.empty / emptyBody (HistoryView.swift:23-28).</summary>
    public static MediaGridEmptyState History { get; } = new(MediaGridEmptyIcon.History, "No watch history",
        "Items you watch will appear here");

    /// <summary>personal.watchlist.empty / emptyTapHint (WatchlistView.swift:85-90).</summary>
    public static MediaGridEmptyState Watchlist { get; } = new(MediaGridEmptyIcon.Watchlist, "Watchlist is empty",
        "Tap the bookmark icon on any item to add it here");

    /// <summary>personal.favorites.empty / emptyTapHint (FavoritesView.swift:447-452).</summary>
    public static MediaGridEmptyState Favorites { get; } = new(MediaGridEmptyIcon.Favorites, "No favorites",
        "Tap the heart icon on any item to add it here");

    /// <summary>personal.favorites.noMovies / emptyAnyBody (FavoritesView.swift:594-615).</summary>
    public static MediaGridEmptyState FavoriteMovies { get; } = new(MediaGridEmptyIcon.Movies, "No favorite movies", FavoritesBody);

    /// <summary>personal.favorites.noTvShows / emptyAnyBody (FavoritesView.swift:594-615), with the tab's capitalisation.</summary>
    public static MediaGridEmptyState FavoriteSeries { get; } = new(MediaGridEmptyIcon.Series, "No favorite TV shows", FavoritesBody);

    /// <summary>person.empty / emptyBody (PersonDetailView.swift:417-423).</summary>
    public static MediaGridEmptyState Filmography { get; } = new(MediaGridEmptyIcon.Movies, "No titles found",
        "There are no movies or series linked to this person yet.");

    /// <summary>collections.empty / emptyBody (TVLibraryCollectionsView.swift:139-150).</summary>
    public static MediaGridEmptyState LibraryCollections { get; } = new(MediaGridEmptyIcon.Collections, "No collections yet",
        "Collections created on the server will appear here.");
}
