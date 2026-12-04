using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private PlaybackTreeReturn? _playbackTreeReturn;
    private bool _playbackTreeTornDown;
    private DetailTreeView? _pendingDetailOffsets;

    internal async Task PrepareEntryArtworkAsync(CancellationToken cancellation)
    {
        // Warm the first visible rows when the Detail models are already available during
        // the transition. A slower Detail data read keeps its existing loading path.
        if (_detail is null) return;
        try { await UiResidency.PrepareVisibleDiskArtworkAsync(this, cancellation); }
        finally { _artworkOwner.PreparingFromDisk = false; }
    }

    private IEnumerable<(string Key, ItemsControl List)> DetailLists() =>
        [(nameof(Seasons), Seasons), (nameof(Cast), Cast),
         (nameof(Trailers), Trailers), (nameof(Similar), Similar), (nameof(CollectionsSection), CollectionsSection.List)];

    private FocusMemoryItem? CaptureEpisodeFocus() =>
        _episodesRail.Remembered is EpisodeView episode && _episodesRail.IndexOf(episode) is var index && index >= 0
            ? new(episode.Episode.ContentId, index, RailRealization.SlotOf(index, _episodesRail.Offset, _episodesRail.Layout.Pitch))
            : null;

    private DetailTreeView CaptureDetailTreeView() => new(PageScroller.VerticalOffset,
        DetailLists().ToDictionary(entry => entry.Key, entry =>
            (entry.List.Tag as Rail)?.CaptureSlotOffset() ?? FindChild<ScrollViewer>(entry.List)?.HorizontalOffset ?? 0));

    private void RestoreDetailTreeOffsets(Rail? focusRail, object? focusItem)
    {
        if (_pendingDetailOffsets is not { } saved) return;
        _pendingDetailOffsets = null;
        UpdateLayout();
        foreach (var (key, list) in DetailLists())
        {
            if (!saved.RailOffsets.TryGetValue(key, out var offset)) continue;
            if (list.Tag is Rail { SlotLayout: not null } rail)
            {
                if (list.Items.Count == 0 || (rail == focusRail && focusItem is not null)) continue; // Restore with its card in RestoreSectionFocus.
                var retries = 0;
                FocusRetry.Until(list, () => !_active || RestoreDetailSlot(rail, offset, rail.Remembered, ++retries), attempts: 30);
            }
            else
            {
                FindChild<ScrollViewer>(list)?.ChangeView(offset, null, null, true);
            }
        }
        PageScroller.ChangeView(null, saved.VerticalOffset, null, true);
        UpdateLayout();
    }

    private static bool RestoreDetailSlot(Rail rail, double offset, object? item, int attempt)
    {
        if (FindChild<ScrollViewer>(rail.List) is not { } scroller) return false;
        // A collection refresh can shorten a row. Give its old extent time to settle before
        // taking the nearest whole slot the refreshed row can show.
        return rail.TryRestoreSlotOffset(scroller, offset, item, force: attempt >= 20)
            && rail.SlotSettled(item);
    }

    void IPlaybackMenuTree.TearDownForPlayback()
    {
        // The journal owns only DetailReturnEntry. This departing instance is terminal; Back constructs a new page.
        if (_active || _playbackTreeTornDown || _playbackTreeReturn is not { } receipt) return;
        // Close artwork and remove every rail ItemsSource, then sever the remaining hero/section/root
        // trees before decoder allocation. Usually Unloaded has already retired the page; repeat safely.
        RetireDetail(); // Also handles a deferred Unloaded after PageFrame removed its fade slot.
        Hero.Children.Clear();
        SupportingSections.Children.Clear();
        PageContent.Children.Clear();
        PageScroller.Content = null;
        Root.Children.Clear();
        Content = null;
        _playbackTreeTornDown = true;
        receipt.TornDown = true;
#if DEBUG_SERVER
        DebugUiMemory.State.Count(DebugUiCounter.PlaybackDetailDetached);
#endif
        Log.Info("Detail: tree detached (playback)");
    }

    private readonly UiResourceOwner _artworkOwner = new(ex =>
        Log.Info($"Detail art release hr=0x{unchecked((uint)ex.HResult):X8}"));
    private readonly CancellationTokenSource _pageWork = new();
    private readonly CancellationToken _pageCancellation;
    private readonly DispatcherTimer _logoGrace = new() { Interval = TimeSpan.FromMilliseconds(350) };

    private void OnDetailLoaded(object sender, RoutedEventArgs args)
    {
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.At("loaded");
#endif
        if (_artworkOwner.IsClosed) return;
        if (CompactLayout)
        {
            if (_detail is { } detail) PublishCompactHero(detail);
            return;
        }
        try
        {
            Editorial.AttachTitleShadows();
            _art ??= new MaskedArt(ArtBox, detail: true);
            if (_detail?.BackdropUrl is { } pending) _art.Show(pending);
        }
        catch (Exception ex) { Log.Error("Detail art", ex); }
    }

    private void OnLogoGrace(object? sender, object args)
    {
        _logoGrace.Stop();
        if (TitleLogo.Opacity == 0) TextTitle.Opacity = 1;
    }

    private void OnLogoOpened(object sender, RoutedEventArgs args)
    {
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.MarkArt(logo: true);
#endif
        _logoGrace.Stop();
        TitleLogo.Opacity = 1;
        TextTitle.Opacity = 0;
    }

    private void OnLogoFailed(object sender, ExceptionRoutedEventArgs args)
    {
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.MarkArt(logo: true);
#endif
        _logoGrace.Stop();
        TextTitle.Opacity = 1;
    }

    private void OnDetailUnloaded(object sender, RoutedEventArgs args)
    {
        // Unloaded follows PageFrame's outgoing fade. A temporary unload of the active page is
        // reversible; navigation away is terminal because Detail uses data-only return entries.
        if (_active)
        {
            _art?.Dispose();
            _art = null;
            return;
        }
        RetireDetail();
    }

    private void RetireDetail()
    {
        if (_artworkOwner.IsClosed) return;
        var released = _artworkOwner.Close() + UiResidency.RetirePage(this);
        _art = null;
        if (!CompactLayout)
        {
            _logoGrace.Stop();
            _logoGrace.Tick -= OnLogoGrace;
            TitleLogo.ImageOpened -= OnLogoOpened;
            TitleLogo.ImageFailed -= OnLogoFailed;
            TitleLogo.Source = null;
        }

        // Drop realized containers and their one-time x:Bind models as well as unrealized items.
        // Browse's cached tree and all journal snapshots, focus returns and scroll memories stay intact.
        foreach (var (_, list) in DetailLists())
            list.ItemsSource = null;
        foreach (var rail in new[] { _seasonsRail, _castRail, _trailersRail, _similarRail, _collectionsRail })
            rail.Remembered = null;
        _episodesRail.Release();
        _episodeSeasons.Clear();
        DetailFacts.ItemsSource = null;
        _tabs.Clear();
        _selectedTab = null;
        _collectionTiles.Clear();
        _similarCards = [];
        _collections = null;
        _detail = null;
        _playEpisode = null;
        _nextUpPlaybackDetail = null;
        _lastFocused = null;
        _actionEntryTarget = null;
        _sectionLoad?.Dispose();
        _collectionsLoad?.Dispose();
        _pageWork.Dispose();
        Loaded -= OnDetailLoaded;
        Unloaded -= OnDetailUnloaded;
        Log.Info($"ui resources: detail retired {released}");
    }
}
