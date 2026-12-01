#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

/// <summary>
/// Home's side of the re-entry experiments "shell-cache" and "home-tree" (docs/ui-memory.md, "Fresh shell and Home tree").
/// Both build Home's rails again from rows already read, never from a new read, and put the remembered card, each row's
/// remembered card and the rails' offsets back; the return refresh then runs as on a cached return.
/// <list type="bullet">
/// <item>"shell-cache=off": the shell holding this page is dropped from the Frame's cache. <see cref="DebugHomeHandoff"/>
/// gives the next shell's Home what it needs (<see cref="DebugSeedHome"/>), and <see cref="DebugRetireRails"/> releases
/// this page's rails once the dropped shell has unloaded.</item>
/// <item>"home-tree=off": the cached shell stays, but when it leaves the tree Home drops its rails, cards and their
/// decoded art (<see cref="DebugDetachHomeTree"/>) and builds them again on its next Loaded
/// (<see cref="DebugReattachHomeTree"/>).</item>
/// </list>
/// </summary>
public sealed partial class BrowsePage
{
    /// <summary>"home-tree": where the dropped rails stood; set while they are gone, cleared when they are rebuilt.</summary>
    private DebugHomeView? _debugDetachedView;

    /// <summary>Offsets for rebuilt rails, put back when return focus is restored (RestoreHomeFocusAsync).</summary>
    private DebugHomeView? _debugPendingOffsets;

    /// <summary>"shell-cache": what the next shell's Home needs from this one, or null when it has no rows to give.</summary>
    internal DebugHomeHandoff? DebugHomeHandoff() =>
        IsHome && _homeClient is { } client && _homeState.AvailableRows.Count > 0
            ? new DebugHomeHandoff(client, _homeProfile, _homeState.AvailableRows, DebugCaptureView())
            : null;

    /// <summary>
    /// "shell-cache": a fresh shell's Home (OnNavigatedTo) starts from the dropped Home's rows and view instead of its first
    /// read. False when there is nothing for it, and the ordinary first load runs.
    /// </summary>
    private bool DebugSeedHome()
    {
        if (!IsHome || Session.Client is not { } client
            || DebugShellHandoffs.TakeHome(client, client.ProfileId) is not { } home) return false;
        try
        {
            DebugSeed(client, home);
            return true;
        }
        catch (Exception ex)
        {
            // The ordinary first load fills Home instead.
            Log.Error("Home seed", ex);
            return false;
        }
    }

    private void DebugSeed(Bale.Core.SiloClient client, DebugHomeHandoff home)
    {
        _homeClient = client;
        _homeProfile = client.ProfileId;
        _homeState.SetLayout(HomeSectionSettings.Load(client));
        _homeState.SetRows(home.AvailableRows);
        // The state the dropped page was left in: shown, then hidden by the navigation with return focus pending. Loaded's
        // ShowHome then holds the return read behind focus restoration, as it does on the cached page.
        _homeState.OnShown();
        _homeState.OnHidden();
        _homeReturnPending = true;
        if (DebugRebuildRows(home.View))
            ShowMarquee((_lastCard?.Card as CardView) ?? _rows[0].Cards.OfType<CardView>().First(), refresh: true);
        else
            ShowEmpty(focus: false);
        DebugUiMemory.State.Count(DebugUiCounter.HomeSeeded);
        Log.Info($"Home: seeded {_rows.Count} rows from the dropped shell (no read)");
    }

    /// <summary>
    /// "home-tree=off" (end of OnUnloaded): the shell left the tree with Home in it. Keep the rows' data and where the rails
    /// stood; drop the rails, their cards and decoded art. A page back in the tree already (a late Unloaded) keeps them.
    /// </summary>
    private void DebugDetachHomeTree()
    {
        _debugPendingOffsets = null;
        if (!IsHome || IsLoaded || _debugDetachedView is not null || _rows.Count == 0
            || DebugReentry.Switches.Enabled("home-tree")) return;
        try
        {
            var rows = _rows.Count;
            // Set first: whatever a failed release leaves behind, the next Loaded rebuilds the rails from the state.
            _debugDetachedView = DebugCaptureView();
            var released = DebugReleaseRows();
            DebugUiMemory.State.Count(DebugUiCounter.HomeTreeDetached);
            Log.Info($"Home: tree detached (home-tree=off) rows={rows} images={released}");
        }
        catch (Exception ex)
        {
            Log.Error("Home tree detach", ex);
        }
    }

    /// <summary>"home-tree" (start of OnLoaded): rebuild the dropped rails before the marquee and focus need them.</summary>
    private void DebugReattachHomeTree()
    {
        if (_debugDetachedView is not { } view) return;
        _debugDetachedView = null;
        try
        {
            var shown = DebugRebuildRows(view);
            Rows.ItemsSource = _rows;
            if (shown)
            {
                // The marquee kept its text, logo and tint; it only needs the rebuilt model of the card it shows.
                _shownMarquee = (_lastCard?.Card as CardView) is { } focused && focused.Key == view.MarqueeKey ? focused
                    : _rows.SelectMany(row => row.Cards).OfType<CardView>().FirstOrDefault(card => card.Key == view.MarqueeKey);
            }
            else
            {
                ShowEmpty(focus: false);
            }
            DebugUiMemory.State.Count(DebugUiCounter.HomeTreeRebuilt);
            Log.Info($"Home: tree rebuilt rows={_rows.Count} (home-tree=off)");
        }
        catch (Exception ex)
        {
            Log.Error("Home tree rebuild", ex);
            Rows.ItemsSource = _rows;
        }
    }

    /// <summary>"shell-cache": this page's shell was dropped and has unloaded; release its rails for good.</summary>
    internal int DebugRetireRails()
    {
        _debugDetachedView = null;
        _debugPendingOffsets = null;
        MarqueeLogo.Source = null;
        return _rows.Count == 0 ? 0 : DebugReleaseRows();
    }

    /// <summary>
    /// Builds the rails from the rows the state holds, then puts back the remembered card, each row's remembered card and
    /// (on the first return focus pass) the offsets from <paramref name="view"/>. False when no row is left to show.
    /// </summary>
    private bool DebugRebuildRows(DebugHomeView view)
    {
        // New models throughout: nothing may point at a card of the rails being replaced.
        _rows.Clear();
        _lastCard = null;
        _pendingMarquee = null;
        UpdateRows(_homeState.Rows, preserveFocus: false);
        if (_rows.Count == 0) return false;
        VisualStateManager.GoToState(this, "Content", false);
        foreach (var row in _rows)
        {
            if (view.RowFocus.TryGetValue(row.Row.Id, out var key)) row.LastFocused = row.Cards.FirstOrDefault(card => card.Key == key);
        }
        // TvSkylineSectionFeed.kt's identity-first resolution, as a quiet refresh resolves the remembered card.
        if (view.Focus is { } target && BrowseFocus.Resolve(_rows.Select(row => row.Row).ToList(), target) is { } position)
        {
            var row = _rows[position.SectionIndex];
            var card = row.Cards[position.ItemIndex];
            row.LastFocused = card;
            _lastCard = (position.SectionIndex, card);
        }
        _returning = _lastCard is not null;
        _debugPendingOffsets = view;
        return true;
    }

    /// <summary>
    /// RestoreHomeFocusAsync, before focus returns: rebuilt rails go back to their offsets without animating, so the
    /// remembered card's rail and row pins that follow find them in place.
    /// </summary>
    private void DebugRestoreHomeOffsets()
    {
        if (_debugPendingOffsets is not { } view) return;
        _debugPendingOffsets = null;
        try
        {
            var restored = 0;
            for (var i = 0; i < _rows.Count; i++)
            {
                if (view.RowOffsets.TryGetValue(_rows[i].Row.Id, out var offset) && DebugRailScroller(i) is { } scroller
                    && scroller.ChangeView(offset, null, null, true)) restored++;
            }
            RowsScroller.ChangeView(null, view.VerticalOffset, null, true);
            UpdateLayout();
            Log.Info($"Home: rebuilt rails offsets restored={restored}/{view.RowOffsets.Count}");
        }
        catch (Exception ex)
        {
            Log.Error("Home rails offsets", ex);
        }
    }

    private DebugHomeView DebugCaptureView()
    {
        var rowFocus = new Dictionary<string, string>(StringComparer.Ordinal);
        var offsets = new Dictionary<string, double>(StringComparer.Ordinal);
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row.LastFocused is { } remembered) rowFocus[row.Row.Id] = remembered.Key;
            if (DebugRailScroller(i) is { } scroller && scroller.HorizontalOffset > 0) offsets[row.Row.Id] = scroller.HorizontalOffset;
        }
        return new DebugHomeView(RememberedTarget(), rowFocus, offsets, RowsScroller.VerticalOffset, _shownMarquee?.Key);
    }

    /// <summary>Releases the rails' decoded art and drops their containers and models; the rows' data stays in the state.</summary>
    private int DebugReleaseRows()
    {
        var released = 0;
        foreach (var card in _rows.SelectMany(row => row.Cards).OfType<CardView>())
        {
            if (card.Image is { } image && Artwork.Track(image) is { } resource) released += resource.Release().Images;
        }
        Rows.ItemsSource = null;
        _rows.Clear();
        _lastCard = null;
        _shownMarquee = _pendingMarquee = null;
        return released;
    }

    private ScrollViewer? DebugRailScroller(int index) =>
        Rows.ContainerFromIndex(index) is DependencyObject container && FindChild<ListView>(container) is { } list
            ? FindChild<ScrollViewer>(list)
            : null;
}
#endif
