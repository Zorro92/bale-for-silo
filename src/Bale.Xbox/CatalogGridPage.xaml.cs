using System.Collections.ObjectModel;
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Microsoft.Kiota.Abstractions;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Bale.Xbox;

/// <summary>TvSectionBrowseScreen.kt: a reusable paged catalog surface, initially backed by Home/library sections.</summary>
public sealed partial class CatalogGridPage : Page, IRestoresFocus
{
#if DEBUG_SERVER
    internal string DebugRoute => _entry?.Source switch
    {
        LibraryCatalogSource source => $"library={source.Query.LibraryId ?? "all"} section={source.Title}"
            + $" sort={source.Query.Filter.Sort.Label}/{source.Query.Filter.Sort.DirectionLabel(source.Query.Filter.Descending)}"
            + $" filters={source.Query.Filter.Facets.ActiveCount} match={(source.Query.Filter.Facets.MatchAll ? "all" : "any")}"
            + $" prefix={source.Query.Filter.NamePrefix ?? "All"}"
            + (source.Query.CollectionId is { } collection ? $" collection={collection}" : string.Empty)
            + (source.Query.PersonalList is { } personal ? $" list={personal}" : string.Empty),
        SectionBrowseSource source => $"library={source.LibraryId ?? "all"} section={source.SectionId} ({source.Title})",
        { } source => $"section={source.Title}",
        _ => string.Empty,
    };
#endif

    private const int Columns = 6;
    private const double ItemRightMargin = 20; // SkylineCatalogGridItemStyle; included in the wrap-grid slot.
    private static readonly ArtworkWidths GridArtwork = ArtworkWidths.Tv1080 with { Poster = 276 };
    private readonly ObservableCollection<CardView> _cards = [];
    private readonly CardMenuHost _cardMenu;
    private readonly CancellationTokenSource _lifetime = new();
    private CatalogGridEntry _entry = null!;
    private ScrollViewer? _scroller;
    private bool _active;
    private bool _pagingCheckQueued;
    private bool _loggedGridPanelFallback;
    private int _focusGeneration;
    private int _lastFocusedIndex;

    public CatalogGridPage()
    {
        InitializeComponent();
        _cardMenu = new CardMenuHost(this, Cards, OpenCard);
        _cardMenu.Changed += item => { if (item is CardView view) _entry.Results.UpdateCard(view.Card); };
        Cards.ItemsSource = _cards;
        Cards.PreviewKeyDown += OnGridPreviewKeyDown;
        MoreRetryButton.PreviewKeyDown += OnRetryPreviewKeyDown;
        Cards.Loaded += (_, _) => { HookScroller(); if (_entry is not null) SyncCards(); };
        Cards.ContainerContentChanging += (_, _) => { UpdateGridLayout(); QueuePagingCheck(); };
        Cards.SizeChanged += (sender, e) => { OnRootSizeChanged(sender, e); QueuePagingCheck(); };
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // A nested Library grid is retained with the cached shell when Detail covers it. Loaded /
        // Unloaded can repeat during reparenting; use the actual tree, not an unconditional toggle.
        if (_active || !IsLoaded || Parent is null || _lifetime.IsCancellationRequested || _entry is null || !_entry.IsCurrent(Session.Client)) return;
        _active = true;
        if (_entry.Results.HasLoaded)
        {
            SyncCards();
            UpdateState();
            OnSourceLoaded();
            QueuePagingCheck();
        }
        else if (!_entry.Results.IsLoading && _entry.Results.Error is null && !_entry.Results.Unavailable)
        {
            await LoadAsync(_entry.Results.Begin());
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && Parent is not null) return;
        _active = false;
        _focusGeneration++;
        // Do not cancel the page lifetime here: a nested grid must still load pages after Back.
        _entry?.Results.StopLoading();
    }

    // Source-specific chrome lives in a partial, not in the section/grid renderer. ToolbarSlot and
    // SourceOverlay are Borders so Native AOT callers can fill Child without casting a presenter.
    partial void ConfigureSource();
    partial void OnSourceLoaded();
    partial void UpdateSourceState();
    partial void OnGridTopUp(ref bool handled);
    partial void OnGridRightEdge(int index, ref bool handled);
    partial void RestoreSourceFocus(ref bool handled);
    partial void CleanupSource();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not CatalogGridEntry entry) return;
        _entry = entry;
        _active = true;
        ConfigureSource();
        PageTitle.Text = UnavailableTitle.Text = entry.Source.Title;
        if (!entry.IsCurrent(Session.Client))
        {
            UnavailablePanel.Visibility = Visibility.Visible;
            return;
        }

        if (!entry.Results.HasLoaded)
        {
            await LoadAsync(entry.Results.Begin());
        }
        else if (IsPersonalGrid)
        {
            await RefreshPersonalAsync();
        }
        else
        {
            SyncCards();
            UpdateState();
            OnSourceLoaded();
            // PageFrame calls IRestoresFocus after layout, before revealing the incoming page.
            QueuePagingCheck();
        }
    }

    private async Task LoadAsync(CatalogGridRequest request)
    {
        if (!_entry.IsCurrent(Session.Client)) return;
        UpdateState();
        try
        {
#if DEBUG_SERVER
            if (_librarySource is { IsPersonal: false, IsCollection: false }) DebugServer.ThrowIfCatalogFaulted();
#endif
            var page = await _entry.Source.LoadPageAsync(_entry.Client.Browse, GridArtwork, request.Continuation, _lifetime.Token);
            if (!_active || _lifetime.IsCancellationRequested || !_entry.IsCurrent(Session.Client) || !_entry.Results.Apply(request, page)) return;
            SyncCards();
            UpdateState();
            OnSourceLoaded();
            // TvSectionBrowseScreen: only first entry/retry restores; later pages never take focus.
            if (!request.Append || (_librarySource?.IsCollection == true && _entry.Results.LoadMoreError is not null)) RestoreFocus();
            QueuePagingCheck();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Log.Error("Catalog grid load", ex);
            // TvLibraryDetailViewModel.kt loadBrowse preserves server feedback and prefixes network
            // failures; collections and personal lists retain their separate error copy.
            var errorMessage = _librarySource is { IsPersonal: false, IsCollection: false }
                ? LibraryBrowseFeed.ErrorMessage(ex) : null;
            // screens/library/TvLibraryDetailScreen.kt / TvLibraryCollectionDetailScreen.kt keep
            // catalog failures retryable, including a 404 for a rejected preserved facet query.
            if (_active && _entry.IsCurrent(Session.Client) && _entry.Results.Fail(request,
                !IsPersonalGrid && _librarySource is null && ex is ApiException { ResponseStatusCode: 404 }, errorMessage))
            {
                UpdateState();
                if ((!request.Append || _librarySource?.IsCollection == true) && !_entry.Results.Unavailable)
                {
                    // TvPersonalScreens.kt PersonalInlineGrid gives an empty/error list's entry
                    // claim to Sort, keeping the controls reachable instead of focusing Retry.
                    if (IsInlinePersonalGrid) RestoreFocus();
                    else FocusRetry.Until(ErrorPanel, () => !_active || RetryButton.Focus(FocusState.Programmatic));
                }
            }
        }
    }

    private double UpdateGridLayout()
    {
        // TvLibraryDetailScreen.kt / TvSectionBrowseScreen.kt keep six columns. Cards.ActualWidth
        // already excludes the alphabet rail's margin; never reserve that space a second time.
        var viewport = (Root.ActualWidth > 0 ? Root.ActualWidth : Window.Current.Bounds.Width) - Cards.Margin.Left - Cards.Margin.Right;
        var measured = Cards.ActualWidth > 0 ? Math.Min(Cards.ActualWidth, viewport) : viewport;
        var layout = CatalogGridLayout.Measure(measured - Cards.Padding.Left - Cards.Padding.Right, Columns, ItemRightMargin);
        var root = Cards.ItemsPanelRoot;
        // CsWinRT AOT can project the panel only as its base type. Integral card widths also fit
        // when the panel must fall back to measuring its first container instead of an explicit slot.
        var panel = root as ItemsWrapGrid;
        if (panel is not null)
        {
            panel.MaximumRowsOrColumns = Columns;
            if (panel.ItemWidth != layout.ItemWidth) panel.ItemWidth = layout.ItemWidth;
        }
        else if (root is not null && !_loggedGridPanelFallback)
        {
            _loggedGridPanelFallback = true;
            Log.Info("Catalog grid panel not projected as ItemsWrapGrid; using measured card widths");
        }
        return layout.CardWidth;
    }

    private MediaCardKind CardKind => _entry.Source is HistoryCatalogSource or SectionBrowseSource or LibraryCatalogSource { IsCollection: true }
        ? MediaCardKind.PushedGridPoster
        : MediaCardKind.GridPoster;

    private void SyncCards()
    {
        var width = UpdateGridLayout();
        var kind = CardKind;
        foreach (var card in _entry.Results.Items.Skip(_cards.Count))
        {
            _cards.Add(new CardView(card, _entry.Source.Title, width, CardHeight(card, width), kind));
        }

        foreach (var view in _cards)
        {
            if (view.Width != width) view.Update(view.Card, _entry.Source.Title, width, CardHeight(view.Card, width), kind);
        }

        HookScroller();
    }

    private static double CardHeight(MediaCard card, double width) => width / card.PosterAspectRatio;

    private void UpdateState()
    {
        var state = _entry.Results;
        var initialLoading = state.IsLoading && !state.HasLoaded;
        // TvLibraryDetailScreen.kt keeps the browse controls in the grid while a query loads and shows
        // an inline loading item under them. Hiding the grid would also hide the focused pill.
        var inlineLoading = initialLoading && _libraryToolbar is not null;
        LoadingRing.IsActive = initialLoading && !inlineLoading;
        LoadingRing.Visibility = LoadingRing.IsActive ? Visibility.Visible : Visibility.Collapsed;
        UnavailablePanel.Visibility = state.Unavailable ? Visibility.Visible : Visibility.Collapsed;
        ErrorPanel.Visibility = state.Error is not null && !state.Unavailable ? Visibility.Visible : Visibility.Collapsed;
        Cards.Visibility = (!initialLoading || inlineLoading) && !state.Unavailable && state.Error is null ? Visibility.Visible : Visibility.Collapsed;
        EmptyMessage.Visibility = state.HasLoaded && _cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MoreErrorPanel.Visibility = state.LoadMoreError is not null ? Visibility.Visible : Visibility.Collapsed;
        MoreLoading.IsActive = state.IsLoading && (state.HasLoaded || inlineLoading);
        MoreLoading.Visibility = MoreLoading.IsActive ? Visibility.Visible : Visibility.Collapsed;
        UpdateSourceState();
    }

    private void HookScroller()
    {
        if (_scroller is null && Rail.FindChild<ScrollViewer>(Cards) is { } scroller)
        {
            _scroller = scroller;
            scroller.ViewChanged += (_, _) => QueuePagingCheck();
        }
    }

    private void QueuePagingCheck()
    {
        if (!_active || _entry is null || _personalRefreshing || _pagingCheckQueued || !_entry.IsCurrent(Session.Client)
            || !_entry.Results.HasMore || _entry.Results.IsLoading || _entry.Results.LoadMoreError is not null) return;
        _pagingCheckQueued = true;
        _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, async () =>
        {
            _pagingCheckQueued = false;
            try
            {
                HookScroller();
                if (!_active || _personalRefreshing || !_entry.IsCurrent(Session.Client) || _scroller is not { } scroller) return;
                var lastVisible = Containers().Where(container =>
                {
                    var top = container.TransformToVisual(scroller).TransformPoint(new Point(0, 0)).Y;
                    return top < scroller.ViewportHeight && top + container.ActualHeight > 0;
                }).Select(container => _cards.IndexOf((CardView)container.Content)).DefaultIfEmpty(-1).Max();
                if (SearchResults.IsNearEnd(lastVisible, _cards.Count) && _entry.Results.BeginMore() is { } request)
                {
                    await LoadAsync(request);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Catalog grid paging", ex);
            }
        });
    }

    private IEnumerable<ContentControl> Containers() => Cards.ItemsPanelRoot?.Children.OfType<ContentControl>().Where(item => item.Content is CardView) ?? [];

    private void FocusAt(int index)
    {
        if (index < 0 || index >= _cards.Count) return;
        var target = _cards[index];
        var generation = ++_focusGeneration;
        Cards.ScrollIntoView(target);
        FocusRetry.Until(Cards, () =>
        {
            if (!_active || generation != _focusGeneration) return true;
            var container = Containers().FirstOrDefault(item => ReferenceEquals(item.Content, target));
            if (container?.Focus(FocusState.Programmatic) != true) return false;
            container.StartBringIntoView();
            return true;
        });
    }

    private void OnGridPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            if (e.Handled || _cardMenu.IsOpen || e.OriginalSource is not ContentControl { Content: CardView view }) return;
            var direction = Direction(e.Key);
            if (direction is null) return;
            var index = _cards.IndexOf(view);
            if (index < 0) return;
            e.Handled = true;
            _focusGeneration++;
            if (direction == GridDirection.Up && index < Columns)
            {
                var handled = false;
                OnGridTopUp(ref handled);
                if (handled) return;
            }

            var target = CatalogGridNavigation.Move(index, _cards.Count, Columns, direction.Value);
            if (target == index && direction == GridDirection.Right)
            {
                var handled = false;
                OnGridRightEdge(index, ref handled);
                if (handled) return;
            }

            if (target != index) FocusAt(target);
            else if (direction == GridDirection.Down && MoreErrorPanel.Visibility == Visibility.Visible)
            {
                MoreRetryButton.Focus(FocusState.Keyboard);
            }
        }
        catch (Exception ex)
        {
            e.Handled = true;
            Log.Error("Section grid navigation", ex);
        }
    }

    private static GridDirection? Direction(VirtualKey key) => key switch
    {
        VirtualKey.Left or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadLeftThumbstickLeft => GridDirection.Left,
        VirtualKey.Right or VirtualKey.GamepadDPadRight or VirtualKey.GamepadLeftThumbstickRight => GridDirection.Right,
        VirtualKey.Up or VirtualKey.GamepadDPadUp or VirtualKey.GamepadLeftThumbstickUp => GridDirection.Up,
        VirtualKey.Down or VirtualKey.GamepadDPadDown or VirtualKey.GamepadLeftThumbstickDown => GridDirection.Down,
        _ => null,
    };

    private void OnRetryPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (Direction(e.Key) is not { } direction) return;
        e.Handled = true;
        if (direction == GridDirection.Up) FocusAt(_lastFocusedIndex);
    }

    private void OnCardFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ContentControl { Content: CardView view } item)
        {
            CardFocus.Apply(item, true);
            _lastFocusedIndex = _cards.IndexOf(view);
        }
    }

    private void OnCardBlur(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ContentControl { Content: CardView } item) CardFocus.Apply(item, false);
    }

    private void OnCardClick(object sender, ItemClickEventArgs e) => OpenCard(e.ClickedItem);

    private void OpenCard(object item)
    {
        if (item is not CardView view || !_entry.IsCurrent(Session.Client)) return;
        _entry.ReturnItemId = view.Card.ContentId;
        _entry.ReturnItemIndex = _cards.IndexOf(view);
        // A Library tab hosts this page in the shell's nested frame; details still cover the shell.
        // A pushed section grid has no current shell and uses its own (outer) PageFrame/journal.
        (ShellPage.Current?.Frame ?? Frame).Navigate(typeof(DetailPage), view.Card.ContentId);
    }

    public void RestoreFocus()
    {
        if (!_active || _entry is null || _personalRefreshing || !_entry.IsCurrent(Session.Client)) return;
        var handled = false;
        RestoreSourceFocus(ref handled);
        if (handled) return;
        if (_cards.Count == 0) return;
        var index = _cards.ToList().FindIndex(view => view.Card.ContentId == _entry.ReturnItemId);
        if (index < 0) index = IsPersonalGrid ? Math.Clamp(_entry.ReturnItemIndex, 0, _cards.Count - 1) : 0;
        FocusAt(index);
    }

    /// <summary>
    /// Restarts the current source after its query changes. The source owns sort/filter state;
    /// the page owns clearing cards, fencing older responses and returning to the first result.
    /// Call on the UI thread, after updating the source, not from ConfigureSource.
    /// </summary>
    public Task ReloadAsync()
    {
        if (!_active || _entry is null || !_entry.IsCurrent(Session.Client)) return Task.CompletedTask;
        // A new sort/filter supersedes any in-flight personal return-target search.
        _personalRestoreVersion++;
        _personalRefreshing = false;
        _focusGeneration++;
        _entry.ReturnItemId = null;
        _entry.ReturnItemIndex = 0;
        _lastFocusedIndex = 0;
        _cards.Clear();
        return LoadAsync(_entry.Results.Begin());
    }

    private async void OnRetryClick(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void OnMoreRetryClick(object sender, RoutedEventArgs e)
    {
        if (_entry.Results.BeginMore(retry: true) is not { } request) return;
        // The footer disappears while loading. Hand focus back before removing its focused button.
        FocusAt(_lastFocusedIndex);
        await LoadAsync(request);
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_entry is not null && _entry.IsCurrent(Session.Client)) SyncCards();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _active = false;
        _focusGeneration++;
        _lifetime.Cancel();
        _entry?.Results.StopLoading();
        CleanupSource();
        base.OnNavigatedFrom(e);
    }
}
