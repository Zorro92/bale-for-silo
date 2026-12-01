using Bale.Xbox.Services;
using Windows.UI.Xaml;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private readonly UiResourceOwner _artworkOwner = new(ex =>
        Log.Info($"Detail art release hr=0x{unchecked((uint)ex.HResult):X8}"));
    private readonly CancellationTokenSource _pageWork = new();
    private readonly CancellationToken _pageCancellation;
    private readonly DispatcherTimer _logoGrace = new() { Interval = TimeSpan.FromMilliseconds(350) };

    private void OnDetailLoaded(object sender, RoutedEventArgs args)
    {
        if (_artworkOwner.IsClosed) return;
        try
        {
            AttachTitleShadow(TitleText, TitleShadow);
            AttachTitleShadow(SubtitleText, SubtitleShadow);
            _art ??= new MaskedArt(ArtBox, "ms-appx:///Assets/ArtMaskDetail.png");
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
        _logoGrace.Stop();
        TitleLogo.Opacity = 1;
        TextTitle.Opacity = 0;
    }

    private void OnLogoFailed(object sender, ExceptionRoutedEventArgs args)
    {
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
        if (_artworkOwner.IsClosed) return;
        var released = _artworkOwner.Close() + UiResidency.RetirePage(this);
        _art = null;
        _logoGrace.Stop();
        _logoGrace.Tick -= OnLogoGrace;
        TitleLogo.ImageOpened -= OnLogoOpened;
        TitleLogo.ImageFailed -= OnLogoFailed;
        TitleLogo.Source = null;

        // Drop realized containers and their one-time x:Bind models as well as unrealized items.
        // Browse's cached tree and all journal snapshots, focus returns and scroll memories stay intact.
        foreach (var list in new[] { Seasons, Episodes, Cast, Trailers, Similar, CollectionPreview, CollectionCards })
            list.ItemsSource = null;
        foreach (var rail in new[] { _seasonsRail, _episodesRail, _castRail, _trailersRail, _similarRail, _collectionPreviewRail, _collectionCardsRail })
            rail.Remembered = null;
        DetailFacts.ItemsSource = null;
        _tabs.Clear();
        _selectedTab = null;
        _collectionTiles.Clear();
        _collectionCardViews.Clear();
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
