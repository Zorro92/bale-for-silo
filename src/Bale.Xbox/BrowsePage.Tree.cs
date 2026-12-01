using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private sealed record DetachedTree(IReadOnlyList<MediaRow> Rows, BrowseTreeView View, bool Playback);
    private DetachedTree? _detachedTree;
    private BrowseTreeView? _pendingTreeOffsets;

    void IPlaybackMenuTree.TearDownForPlayback()
    {
        // PlayerPage calls after the outgoing fade; cached pages can be far below the current Detail.
        // Unloaded can be delivered on a later layout after the fade slot was removed. Finish
        // reversible presentation cleanup now as well; its eventual Unloaded remains idempotent.
        ReleaseBrowsePresentation();
        DetachTree(playback: true);
    }

    /// <summary>Keep Home's cached skeleton/data, but rebuild its heavy tree on return in every build.</summary>
    private void DetachHomeTree()
    {
        // A delayed Unloaded must not detach a page that is already visible again.
        if (!IsHome || IsLoaded) return;
#if DEBUG_SERVER
        if (DebugReentry.Switches.Enabled("home-tree")) return;
#endif
        DetachTree(playback: false);
    }

    private void DetachTree(bool playback)
    {
        if (_detachedTree is { } existing)
        {
            if (playback && !existing.Playback)
            {
                _detachedTree = existing with { Playback = true };
                MarqueeLogo.Source = null;
            }
            return;
        }
        if (_rows.Count == 0 && !_loading && !_homeState.IsLoading) return;
        try
        {
            _pendingTreeOffsets = null;
            // Keep Core data only, never a RowView/CardView/BitmapImage or XAML container in this snapshot.
            _detachedTree = new(_rows.Select(row => row.Row).ToList(), CaptureTreeView(), playback);
            _focusVersion++;
            _focusFirstRow = false;
            Rows.LayoutUpdated -= OnRowsLayoutUpdated;
            _marqueeTimer.Stop();
            _logoGrace.Stop();
            var released = ReleaseTreeRows();
            if (playback) MarqueeLogo.Source = null;
#if DEBUG_SERVER
            DebugUiMemory.State.Count(playback ? DebugUiCounter.PlaybackBrowseDetached : DebugUiCounter.HomeTreeDetached);
#endif
            Log.Info($"Browse: tree detached ({(playback ? "playback" : "home-tree=off")}) rows={_detachedTree.Rows.Count} images={released}");
        }
        catch (Exception ex) { Log.Error("Browse tree detach", ex); }
    }

    // A first read can complete after the shell was covered; hold its data without constructing hidden cards.
    private bool StoreDetachedRows(IReadOnlyList<MediaRow> rows)
    {
        if (_detachedTree is not { } saved) return false;
        _detachedTree = saved with { Rows = rows };
        _savedListFallbackPending = _forYou && rows.Count == 0;
        return true;
    }

    private void ReattachTree()
    {
        if (_detachedTree is not { } saved) return;
        try
        {
            // Home may have a new local section layout; other roots keep their exact rows as read.
            var shown = RebuildTreeRows(IsHome ? _homeState.Rows : saved.Rows, saved.View);
            Rows.ItemsSource = _rows;
            if (shown)
            {
                var marquee = (_lastCard?.Card as CardView) is { } focused && focused.Key == saved.View.MarqueeKey ? focused
                    : _rows.SelectMany(row => row.Cards).OfType<CardView>().FirstOrDefault(card => card.Key == saved.View.MarqueeKey)
                        ?? _rows[0].Cards.OfType<CardView>().FirstOrDefault();
                if (saved.Playback) ShowMarquee(marquee, refresh: true);
                else _shownMarquee = marquee; // Ordinary Home returns keep their logo/text/tint.
            }
            else ShowEmpty(focus: false);
            _detachedTree = null;
#if DEBUG_SERVER
            DebugUiMemory.State.Count(saved.Playback ? DebugUiCounter.PlaybackBrowseRebuilt : DebugUiCounter.HomeTreeRebuilt);
#endif
            Log.Info($"Browse: tree rebuilt ({(saved.Playback ? "playback" : "home-tree=off")}) rows={_rows.Count}");
        }
        catch (Exception ex)
        {
            Log.Error("Browse tree rebuild", ex);
            Rows.ItemsSource = _rows;
        }
    }

    /// <summary>TvSkylineSectionFeed.kt's identity-first focus resolution, also used by quiet refreshes.</summary>
    private bool RebuildTreeRows(IReadOnlyList<MediaRow> rows, BrowseTreeView view)
    {
        _rows.Clear();
        _lastCard = null;
        _pendingMarquee = null;
        UpdateRows(rows, preserveFocus: false);
        if (_rows.Count == 0) return false;
        VisualStateManager.GoToState(this, "ContentState", false);
        _lastCard = BrowseTreeRestore.Restore(_rows, view);
        _returning = _lastCard is not null;
        _pendingTreeOffsets = view;
        return true;
    }

    /// <summary>Before return focus, put every rail and the page back without animating.</summary>
    private void RestoreTreeOffsets()
    {
        if (_pendingTreeOffsets is not { } view) return;
        _pendingTreeOffsets = null;
        try
        {
            var restored = 0;
            for (var i = 0; i < _rows.Count; i++)
                if (view.RowOffsets.TryGetValue(_rows[i].Row.Id, out var offset) && TreeRailScroller(i) is { } scroller
                    && scroller.ChangeView(offset, null, null, true)) restored++;
            RowsScroller.ChangeView(null, view.VerticalOffset, null, true);
            UpdateLayout();
            Log.Info($"Browse: rebuilt rails offsets restored={restored}/{view.RowOffsets.Count}");
        }
        catch (Exception ex) { Log.Error("Browse rails offsets", ex); }
    }

    private BrowseTreeView CaptureTreeView()
    {
        var rowFocus = new Dictionary<string, string>(StringComparer.Ordinal);
        var offsets = new Dictionary<string, double>(StringComparer.Ordinal);
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.LastFocused is { } remembered) rowFocus[row.Row.Id] = remembered.Key;
            if (TreeRailScroller(i) is { } scroller) offsets[row.Row.Id] = scroller.HorizontalOffset;
        }
        return new(RememberedTarget(), rowFocus, offsets, RowsScroller.VerticalOffset, _shownMarquee?.Key);
    }

    private int ReleaseTreeRows()
    {
        var released = 0;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (Rows.ContainerFromIndex(i) is DependencyObject container && FindChild<ListView>(container) is { } list)
            {
                if (list.Tag is Rail rail) rail.Remembered = null;
                list.ItemsSource = null;
            }
            foreach (var card in _rows[i].Cards.OfType<CardView>())
                if (card.Image is { } image && Artwork.Track(image) is { } resource) released += resource.Release().Images;
            _rows[i].LastFocused = null;
            _rows[i].Cards.Clear();
        }
        Rows.ItemsSource = null;
        _rows.Clear();
        _lastCard = null;
        _shownMarquee = _pendingMarquee = null;
        return released;
    }

    private ScrollViewer? TreeRailScroller(int index) =>
        Rows.ContainerFromIndex(index) is DependencyObject container && FindChild<ListView>(container) is { } list
            ? FindChild<ScrollViewer>(list) : null;
}
