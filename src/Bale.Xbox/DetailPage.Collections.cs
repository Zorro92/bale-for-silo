using System.Collections.ObjectModel;
using Bale.Core;
using Bale.Core.Browse;
using Bale.Core.Detail;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox;

/// <summary>
/// The collections row of a movie or series page (Android TV cb2c32d8a: TvItemCollectionsRow.kt, TvItemDetailScreen.kt,
/// TvItemDetailViewModel.loadCollections). It is read after the hero, never in its way, and shows nothing until its read
/// answers; a later read that fails keeps it, and every return to the page reads it again.
/// </summary>
public sealed partial class DetailPage
{
    private double DetailPosterWidth => CollectionsSection.CardWidth;
    private double DetailPosterHeight => CollectionsSection.CardHeight;

    private CardView DetailPoster(MediaCard card, string title, bool hasCardMenu = true) =>
        new(card, title, DetailPosterWidth, DetailPosterHeight, MediaCardKind.DetailPoster, owner: _artworkOwner,
            layout: LayoutV2.Enabled ? LayoutV2.Tokens : null) { HasCardMenu = hasCardMenu };

    private readonly Rail _collectionsRail;
    private readonly ObservableCollection<BrowseTileView> _collectionTiles = new();
    private ItemCollectionsRow? _collections;
    private CancellationTokenSource? _collectionsLoad;
    private bool _collectionsShown;
    // The collections-row card a page was opened from (TvDetailReturnRail.Collections), by its ReturnIndex key.
    private string? _returnCollectionsKey;

    private async Task LoadCollectionsAsync(ItemDetail detail)
    {
        _collectionsLoad?.Cancel();
        _collectionsLoad?.Dispose();
        var load = _collectionsLoad = new CancellationTokenSource();
        if (!ItemCollections.Asks(detail.Type) || Session.Client is not { } client) return;
        try
        {
            var row = await client.Detail.CollectionsAsync(detail, load.Token);
            if (!load.IsCancellationRequested && _active && _detail?.ContentId == detail.ContentId) ShowCollections(row);
        }
        catch (OperationCanceledException) when (load.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // TvItemDetailViewModel.loadCollections: a failed read keeps the row on screen (none on a first load).
            Log.Error("Detail collections", ex);
        }
    }

    /// <summary>
    /// TvItemCollectionsRowSection: the collection's name or "Also in" over one of two rails. A read that keeps the same
    /// cards updates them in place, so focus and the rail's position stay; one that changes them while the row has focus
    /// puts focus back on the same card, or on the rail.
    /// </summary>
    private void ShowCollections(ItemCollectionsRow? row)
    {
        var focused = FocusManager.GetFocusedElement() as DependencyObject;
        var hadFocus = _collectionsShown && IsWithin(focused, CollectionsSection);
        if (row is null)
        {
            // The row went away under focus: go to the section above it, as Up would.
            if (hadFocus) MoveSectionFocus(focused, FocusNavigationDirection.Up);
            _collections = null;
            _collectionTiles.Clear();
            _collectionsRail.Remembered = null;
            PlaceCollectionsSection(false);
            return;
        }

        var previous = _collections;
        _collections = row;
        CollectionsSection.Title = row.Title;
        if (previous is not null && previous.IsPreview == row.IsPreview
            && previous.Cards.Select(card => card.ContentId).SequenceEqual(row.Cards.Select(card => card.ContentId), StringComparer.Ordinal))
        {
            // The same cards: refresh what RelatedTemplate binds one way (watched, episodes left), keeping the art it shows.
            var views = _collectionTiles.OfType<CardView>().ToList();
            for (var index = 0; index < views.Count && index < row.Cards.Count; index++)
            {
                var shown = views[index].Card;
                var card = row.Cards[index];
                if (shown.Flags != card.Flags || shown.EpisodesLeft != card.EpisodesLeft) views[index].UpdateCard(card with { ImageUrl = shown.ImageUrl });
            }

            PlaceCollectionsSection(true);
            return;
        }

        var key = hadFocus ? FocusedCollectionsKey(focused) : null;
#if DEBUG_SERVER
        var oldIndex = key is not null ? previous?.ReturnIndex(key) ?? -1 : -1;
#endif
        _collectionTiles.Clear();
        foreach (var card in row.Cards)
            _collectionTiles.Add(DetailPoster(card, row.Title, hasCardMenu: !row.IsPreview));
        if (row.IsPreview)
            _collectionTiles.Add(new CollectionExploreAllView(DetailPosterWidth, DetailPosterHeight));

        _collectionsRail.Remembered = null;
        PlaceCollectionsSection(true);
        if (hadFocus)
        {
            var index = key is null ? -1 : row.ReturnIndex(key);
#if DEBUG_SERVER
            if (XamlFocusRouter.Enabled && index < 0 && oldIndex >= 0)
                index = RouterReplacementIndex("collections", _collectionTiles.Count, oldIndex);
#endif
            var target = CollectionsView(index);
            var generation = ++_focusGeneration;
            FocusRetry.Until(PageContent, () =>
            {
                if (!_active || generation != _focusGeneration) return true;
                if (target is null) return _collectionsRail.Focus(FocusState.Keyboard);
                if (_collectionsRail.FocusItem(target, FocusState.Keyboard)) return true;
                // A reloaded row starts at its first card; a remembered card further along has no container yet.
                _collectionsRail.Reveal(target);
                return false;
            });
        }
    }

    /// <summary>The view at a <see cref="ItemCollectionsRow.ReturnIndex"/>: a title or Explore all, or an "Also in" card.</summary>
    private BrowseTileView? CollectionsView(int index) =>
        index >= 0 && index < _collectionTiles.Count ? _collectionTiles[index] : null;

    private static string? FocusedCollectionsKey(DependencyObject? focused)
    {
        for (var node = focused; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ContentControl { Content: BrowseTileView tile }) return tile.Key;
        }

        return null;
    }

    /// <summary>
    /// TVSeriesDetailView.swift:302-309 places Collections after Cast. The XAML declares the movie order
    /// (TVMovieDetailView.swift:121-139). Only add Collections when it has cards, since StackPanel.Spacing counts
    /// collapsed children.
    /// </summary>
    private void PlaceCollectionsSection(bool shown)
    {
        var children = SupportingSections.Children;
        var index = children.IndexOf(CollectionsSection);
        _collectionsShown = shown;
        if (!shown)
        {
            if (index >= 0)
            {
                children.RemoveAt(index);
                UpdateCompactSupportingGaps();
            }
            return;
        }

        var afterCast = _detail?.IsSeries == true;
        if (index >= 0 && (afterCast
            ? index == children.IndexOf(CastSection) + 1
            : index == children.IndexOf(SimilarSection) - 1)) return;

        if (index >= 0) children.RemoveAt(index);
        var target = afterCast ? children.IndexOf(CastSection) + 1 : children.IndexOf(SimilarSection);
        children.Insert(target, CollectionsSection);
        UpdateCompactSupportingGaps();
    }

    private void OnCollectionClick(object sender, ItemClickEventArgs e)
    {
        try
        {
            OpenCollectionsItem(e.ClickedItem);
        }
        catch (Exception ex)
        {
            Log.Error("Detail open collection", ex);
        }
    }

    private bool IsCollectionsItem(object item) =>
        item is BrowseTileView tile && _collectionTiles.Contains(tile);

    /// <summary>
    /// TvAppNavigation.kt onOpenCollection / onCollectionItem: Explore all and "Also in" cards open their collection; a
    /// preview title opens with no library, since a collection's titles can live in other libraries. Back lands on the
    /// card that opened the page (TvItemDetailScreen.kt recordReturn).
    /// </summary>
    private void OpenCollectionsItem(object item)
    {
        if (_collections is not { } row || Session.Client is not { } client) return;
        switch (item)
        {
            case CollectionExploreAllView when row.Collection is { } collection:
                OpenCollection(row, collection, ItemCollectionsRow.ExploreAllKey, client);
                break;
            case CardView { Card: { IsCollection: true } card }:
                OpenCollection(row, card, card.ContentId, client);
                break;
            case CardView { Card: var card }:
                RecordCollectionsReturn(card.ContentId);
                NavigateWithReturn(typeof(DetailPage), card.ContentId);
                break;
        }
    }

    private void OpenCollection(ItemCollectionsRow row, MediaCard collection, string key, SiloClient client)
    {
        RecordCollectionsReturn(key);
        NavigateWithReturn(typeof(CatalogGridPage), new CatalogGridEntry(row.Open(collection, client.LibraryBrowse), client));
    }

    private void RecordCollectionsReturn(string key)
    {
        _returnCastIndex = null;
        _returnSimilarId = null;
        _returnPlaybackFocus = null;
        _returnTrailerKey = null;
        _returnCollectionsKey = key;
    }
}
