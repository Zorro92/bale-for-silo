using Bale.Core.Browse;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private sealed record DetachedTree(IReadOnlyList<MediaRow> Rows, BrowseTreeView View, bool Playback);
    private DetachedTree? _detachedTree;
    private BrowseTreeView? _pendingTreeOffsets;

    /// <summary>Rails not put back yet (row id → horizontal offset): rows Home builds after its return restore their own.</summary>
    private Dictionary<string, double>? _pendingRowOffsets;
    private double _pendingVerticalOffset;

    /// <summary>A rebuilt Home opens with its focused row pinned under the marquee (off for the re-entry "rail" ablation).</summary>
    private bool _returnPinsRow;

    /// <summary>
    /// Layout passes a slot row's card waits for the row to show its restored offset (Rail.SlotSettled) before taking focus
    /// anyway: a row that cannot show it any more, such as one a refresh shortened, is entered where it stands.
    /// </summary>
    private const int SlotSettleWaits = 10;

    /// <summary>A rebuilt Home's return is being prepared: build only what it shows until its focus has settled.</summary>
    private bool _rowsAheadHeld;
    private bool _rowsAheadQueued;

    /// <summary>The destination the last ViewChanging planned for: an animation repeats it every frame.</summary>
    private double _plannedScrollOffset = double.NaN;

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
                MarqueeLogo?.Source = null;
            }
            return;
        }
        if (_rows.Count == 0 && !_loading && !_homeState.IsLoading) return;
        try
        {
            // Before the waiting offsets go: rows not built since the last return keep their focus, offset and height.
            var view = CaptureTreeView();
            _pendingTreeOffsets = null;
            _pendingRowOffsets = null;
            _rowsAheadHeld = false;
            // Keep Core data only, never a RowView/CardView/BitmapImage or XAML container in this snapshot.
            _detachedTree = new(_rows.Select(row => row.Row).ToList(), view, playback);
            _focusVersion++;
            _focusFirstRow = false;
            Rows.LayoutUpdated -= OnRowsLayoutUpdated;
            _marqueeTimer.Stop();
            _logoGrace.Stop();
            var released = ReleaseTreeRows(keepArtwork: IsHome && !playback);
            if (playback) MarqueeLogo?.Source = null;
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
            _preparePlaybackArtwork = IsHome && saved.Playback;
            var shown = RebuildTreeRows(IsHome ? _homeState.Rows : saved.Rows, saved.View);
            Rows.ItemsSource = _rows;
            if (shown)
            {
                var marquee = (_lastCard?.Card as CardView) is { } focused && focused.Key == saved.View.MarqueeKey ? focused
                    : _rows.SelectMany(row => row.Cards).OfType<CardView>().FirstOrDefault(card => card.Key == saved.View.MarqueeKey)
                        ?? FirstCard();
                if (saved.Playback) ShowMarquee(marquee, refresh: true);
                else _shownMarquee = marquee; // Ordinary Home returns keep their logo/text/tint.
            }
            else ShowEmpty(focus: false);
            _detachedTree = null;
#if DEBUG_SERVER
            DebugUiMemory.State.Count(saved.Playback ? DebugUiCounter.PlaybackBrowseRebuilt : DebugUiCounter.HomeTreeRebuilt);
#endif
            Log.Info($"Browse: tree rebuilt ({(saved.Playback ? "playback" : "home-tree=off")}) rows={_rows.Count(row => row.IsRealized)}/{_rows.Count}");
        }
        catch (Exception ex)
        {
            Log.Error("Browse tree rebuild", ex);
            Rows.ItemsSource = _rows;
        }
    }

    /// <summary>
    /// TvSkylineSectionFeed.kt's identity-first focus resolution, also used by quiet refreshes. Home builds only the rows
    /// its return shows; the rest wait as placeholders of their measured height (docs/ui-memory.md, "Virtualized Home return").
    /// </summary>
    private bool RebuildTreeRows(IReadOnlyList<MediaRow> rows, BrowseTreeView view)
    {
#if DEBUG_SERVER
        var started = DebugHomeReturnTiming.Shared.Now();
#endif
        _rows.Clear();
        _lastCard = null;
        _pendingMarquee = null;
        _returnPinsRow = false;
        if (IsHome)
        {
            if (!RebuildHomeRows(rows, view)) return false;
        }
        else
        {
            UpdateRows(rows, preserveFocus: false);
            if (_rows.Count == 0) return false;
            _pendingVerticalOffset = view.VerticalOffset;
        }
        VisualStateManager.GoToState(this, "ContentState", false);
        if (!UsesHomeFocusMemory)
        {
            _lastCard = BrowseTreeRestore.Restore(_rows, view);
#if DEBUG_SERVER
            DebugNavigationHistory.Shared.Add("home", $"rebuild focus={(_lastCard is { } restored ? $"row{restored.Row + 1} card{_rows[restored.Row].Cards.IndexOf(restored.Card)}" : "-")}"
                + $" saved={DebugFocusAddress(view.Focus)} rows={(_rows.Select(row => row.Row.Id).SequenceEqual(view.RowOrder ?? []) ? "same" : "changed")}");
#endif
            _returning = _lastCard is not null;
            _pendingTreeOffsets = view;
            _pendingRowOffsets = new Dictionary<string, double>(view.RowOffsets, StringComparer.Ordinal);
        }
#if DEBUG_SERVER
        DebugHomeReturnTiming.Shared.RecordRowsRebuilt(started, _rows.Count(row => row.IsRealized), _rows.Count,
            _rows.Sum(row => row.Cards.Count));
#endif
        return true;
    }

    /// <summary>
    /// Every row comes back as a RowView, so the page keeps its full height and each row's identity, but only the rows
    /// whose rails the return shows (and the focused one) get cards now. The others hold their measured height
    /// (BrowseTreeView.RowHeights) until scrolling reaches them; the rows one beyond follow once focus has settled.
    /// </summary>
    private bool RebuildHomeRows(IReadOnlyList<MediaRow> rows, BrowseTreeView view)
    {
        var shown = rows.Where(row => row.Cards.Count > 0).ToList();
        if (shown.Count == 0) return false;
        var focused = BrowseFocus.Resolve(shown, view.Focus)?.SectionIndex;
#if DEBUG_SERVER
        if (UsesHomeFocusMemory) focused = _homeFocusMemory.ResolveZone(shown);
#endif
        var heights = HomeRowVirtualization.ResolveInnerRowHeights(shown, view.RowHeights,
            LayoutV2.Enabled ? LayoutV2.Tokens : null);
        _returnPinsRow = true;
#if DEBUG_SERVER
        // Re-entry ablation "rail" (docs/ui-memory.md): nothing re-pins, so the page stays at the offset it was left at.
        _returnPinsRow = !DebugReentryOff("rail");
#endif
        // The compact preview's first screen: the first row's lead gap tops the stack and every row pins on the landing line.
        var rowBottomMargin = CompactRowBottomMargin;
        var topPadding = CompactRowLeadGap(shown[0]);
        var focusedLeadGap = focused is { } index && index >= 0 && index < shown.Count ? CompactRowLeadGap(shown[index]) : 0;
        _pendingVerticalOffset = HomeRowVirtualization.ReturnVerticalOffset(heights, focused, view.VerticalOffset,
            !_returnPinsRow, rowBottomMargin, topPadding, focusedLeadGap);
        var railTops = Enumerable.Repeat(LayoutV2.Enabled ? LayoutV2.Tokens.HeadingRailTop : HomeRowVirtualization.EstimateRailTop, shown.Count).ToArray();
        var build = HomeRowVirtualization.RowsToBuild(heights, railTops,
            _pendingVerticalOffset, RowsViewportHeight, focused, buffer: 0, rowBottomMargin, topPadding);
        _updatingRows = true;
        try
        {
            for (var i = 0; i < shown.Count; i++) _rows.Add(new RowView(shown[i], realize: build.Contains(i), placeholderHeight: heights[i],
                layout: LayoutV2.Enabled ? LayoutV2.Tokens : null, deferArtwork: true));
        }
        finally
        {
            _updatingRows = false;
        }
        UpdateCompactLandingPadding();
        _rowsAheadHeld = true;
        return true;
    }

    /// <summary>Before return focus, put the built rails and the page back without animating; rows built later restore their own.</summary>
    private void RestoreTreeOffsets()
    {
        if (UsesHomeFocusMemory || _pendingTreeOffsets is not { } view) return;
        _pendingTreeOffsets = null;
#if DEBUG_SERVER
        var started = DebugHomeReturnTiming.Shared.Now();
#endif
        try
        {
            // PinRow's target: where layout put the focused row, even if Home's section layout changed rows above it since.
            if (_returnPinsRow && _lastCard is { } last && RowPinOffset(last.Row) is { } top) _pendingVerticalOffset = top;
            RealizeVisibleRows(_pendingVerticalOffset);
            RestoreRailOffsets(force: false);
            RowsScroller.ChangeView(null, _pendingVerticalOffset, null, true);
#if DEBUG_SERVER
            var layout = DebugHomeReturnTiming.Shared.Now();
#endif
            UpdateLayout();
#if DEBUG_SERVER
            DebugHomeReturnTiming.Shared.RecordLayoutCall(layout);
#endif
            RestoreRailOffsets(force: true);
            var waiting = _pendingRowOffsets?.Count ?? 0;
            Log.Info($"Browse: rebuilt rails offsets restored={view.RowOffsets.Count - waiting}/{view.RowOffsets.Count} waiting={waiting}");
        }
        catch (Exception ex) { Log.Error("Browse rails offsets", ex); }
#if DEBUG_SERVER
        DebugHomeReturnTiming.Shared.RecordScroll(started);
#endif
    }

    /// <summary>
    /// Puts every built rail back; <paramref name="force"/> also where the extent measured so far looks too short. A slot
    /// rail is never forced here: clamping before its extent is measured would lose an end position, so it keeps waiting
    /// in FinishRailSetup (forced only on its last passes).
    /// </summary>
    private void RestoreRailOffsets(bool force)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!_rows[i].IsRealized) continue;
            if (TreeModelView(i) is { } view) RestoreModelOffset(_rows[i], view);
            else if (TreeRailList(i) is { } list) TryRestoreRailOffset(_rows[i], list, force && _rows[i].SlotLayout is null);
        }
    }

    /// <summary>
    /// Puts <paramref name="row"/>'s rail where it stood once its ScrollViewer exists, after wiring Rail's scroll ownership
    /// (b57821c's start-offset guard), which a rail attached after its Loaded would otherwise only get on first focus.
    /// False while it has to wait for a layout.
    /// </summary>
    private bool TryRestoreRailOffset(RowView row, ListView list, bool force)
    {
        if (FindChild<ScrollViewer>(list) is not { } scroller) return false;
        var rail = list.Tag as Rail;
        rail?.EnsureScroller();
        if (_pendingRowOffsets is null || !_pendingRowOffsets.TryGetValue(row.Row.Id, out var offset)) return true;
        if (row.SlotLayout is not null)
        {
            // Asked for once the row can hold it; the rail then holds it (and steps from it) until focus comes back.
            if (rail is null || !rail.TryRestoreSlotOffset(scroller, offset, row.LastFocused, force)) return false;
        }
        else
        {
            // ItemsStackPanel knows the rail's extent only after measuring its cards: an earlier ChangeView would clamp short.
            if (!force && offset > 0 && scroller.ScrollableWidth < offset - 1) return false;
            if (Math.Abs(scroller.HorizontalOffset - offset) >= 0.5 && !scroller.ChangeView(offset, null, null, true)) return false;
        }
        _pendingRowOffsets.Remove(row.Row.Id);
        return true;
    }

    /// <summary>A rail attached before its first layout restores its offset on the layout passes that follow (at most 20).</summary>
    private void FinishRailSetup(ListView list, RowView row)
    {
        if (RailSettled(list, row, force: false)) return;
        var attempts = 20;
        void OnLayout(object? sender, object e)
        {
            try
            {
                // The last passes put the offset back even if the measured extent still looks short (cards removed).
                if (RailSettled(list, row, force: attempts <= 2) || --attempts <= 0) Stop();
            }
            catch (Exception ex)
            {
                Stop();
                Log.Error("Browse rail offset", ex);
            }
        }
        void OnUnloaded(object sender, RoutedEventArgs e) => Stop();
        void Stop()
        {
            list.LayoutUpdated -= OnLayout;
            list.Unloaded -= OnUnloaded;
        }
        list.LayoutUpdated += OnLayout;
        list.Unloaded += OnUnloaded;
    }

    /// <summary>
    /// The rail's offset is back. A slot rail must also show it laid out (Rail.SlotSettled, asked for again if something
    /// moved the row): a row the return does not focus has nothing else to put it back once its extent is measured.
    /// </summary>
    private bool RailSettled(ListView list, RowView row, bool force)
    {
#if DEBUG_SERVER
        if (UsesHomeFocusMemory)
            return ReferenceEquals(row, _homeFocusMoveRow) || list.Tag is not Rail storedRail
                || storedRail.PlaceStoredOffset(StoredRowItem(row).Offset);
#endif
        return TryRestoreRailOffset(row, list, force)
            && (row.SlotLayout is null || list.Tag is not Rail rail || rail.SlotSettled(row.LastFocused));
    }

    /// <summary>Builds the rows whose rails show at <paramref name="verticalOffset"/> (a scroll's destination) and the focused row.</summary>
    private void RealizeVisibleRows(double? verticalOffset = null)
    {
        if (!IsHome || AllRowsBuilt()) return;
        foreach (var index in PlanRows(verticalOffset, buffer: 0)) RealizeRow(index, "view");
    }

    /// <summary>
    /// The rows one beyond the visible rails and the focused row, one per low-priority callback: Up/Down then find them
    /// built instead of building on the key press. Held while a return is prepared, so it never adds to the return.
    /// </summary>
    private void QueueRowsAhead()
    {
        if (!IsHome || _rowsAheadHeld || _rowsAheadQueued || !_isLoaded || AllRowsBuilt()) return;
        _rowsAheadQueued = true;
        _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, BuildNextRowAhead);
    }

    private void BuildNextRowAhead()
    {
        _rowsAheadQueued = false;
        try
        {
            if (!IsHome || _rowsAheadHeld || !_isLoaded) return;
            foreach (var index in PlanRows(null, buffer: 1))
            {
                if (_rows[index].IsRealized) continue;
                RealizeRow(index, "ahead");
                QueueRowsAhead();
                return;
            }
        }
        catch (Exception ex) { Log.Error("Home rows ahead", ex); }
    }

    /// <summary>The return is prepared, or the viewer has moved on: build the rows beyond what is shown from now on.</summary>
    private void ReleaseRowsAhead()
    {
        _rowsAheadHeld = false;
        QueueRowsAhead();
    }

    private void OnRowsViewChanging(object? sender, ScrollViewerViewChangingEventArgs e)
    {
        // Ahead of the scroll: the rails its destination shows are built before it gets there (once per destination).
        var destination = e.FinalView.VerticalOffset;
        if (Math.Abs(destination - _plannedScrollOffset) < 1) return;
        _plannedScrollOffset = destination;
        try { RealizeVisibleRows(destination); }
        catch (Exception ex) { Log.Error("Home rows on scroll", ex); }
    }

    private void OnRowsViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        QueueHomeArtwork();
        if (e.IsIntermediate) return;
        _plannedScrollOffset = double.NaN;
        try
        {
            RealizeVisibleRows();
            QueueRowsAhead();
        }
        catch (Exception ex) { Log.Error("Home rows on scroll", ex); }
    }

    /// <summary>Builds row <paramref name="index"/>'s cards and attaches its rail if its container exists (else its Loaded does).</summary>
    private void RealizeRow(int index, string reason)
    {
        if (index < 0 || index >= _rows.Count || _rows[index].IsRealized) return;
#if DEBUG_SERVER
        var started = DebugHomeReturnTiming.Shared.Now();
#endif
        var row = _rows[index];
        row.Realize();
        if (Rows.ContainerFromIndex(index) is DependencyObject container && FindChild<MediaRail>(container) is { IsAttached: false } shelf)
            AttachRail(shelf, row);
#if DEBUG_SERVER
        if (DebugHomeReturnTiming.Shared.IsActive) DebugHomeReturnTiming.Shared.RecordRowBuilt(started, row.Cards.Count);
        else Log.Info($"Home: row {index + 1}/{_rows.Count} built ({reason}) cards={row.Cards.Count} in {DebugHomeReturnTiming.Shared.ElapsedMs(started)} ms");
#endif
    }

    private bool AllRowsBuilt()
    {
        for (var i = 0; i < _rows.Count; i++)
            if (!_rows[i].IsRealized) return false;
        return true;
    }

    private IReadOnlyList<int> PlanRows(double? verticalOffset, int buffer)
    {
        var heights = new double[_rows.Count];
        var railTops = new double[_rows.Count];
        for (var i = 0; i < _rows.Count; i++)
        {
            heights[i] = MeasureRowInnerHeight(i, _rows[i]);
            railTops[i] = LayoutV2.Enabled ? LayoutV2.Tokens.HeadingRailTop : HomeRowVirtualization.EstimateRailTop;
        }
        // Until RestoreTreeOffsets runs, the page is still where the dropped tree left it: plan for where it is going.
        var offset = verticalOffset ?? (_pendingTreeOffsets is not null ? _pendingVerticalOffset : RowsScroller.VerticalOffset);
        return HomeRowVirtualization.RowsToBuild(heights, railTops, offset, RowsViewportHeight, _lastCard?.Row, buffer,
            CompactRowBottomMargin, CompactRowLeadGap(0));
    }

    /// <summary>SkylineRowGap's bottom margin: the compact preview's keeps the next row's heading off the first screen.</summary>
    private double CompactRowBottomMargin => LayoutV2.Enabled ? LayoutV2.Tokens.GapMedium : CompactDetail?.LandingRowGap ?? HomeRowVirtualization.RowBottomMargin;

    /// <summary>
    /// The compact preview's gap from the rows' viewport top to a row on the landing line (DetailPreviewLayout.LandingLeadGap);
    /// 0 in the default layout, where a pinned row sits at the viewport top.
    /// </summary>
    private double CompactRowLeadGap(MediaRow row) => LayoutV2.Enabled ? 0 : CompactDetail?.LandingLeadGap(row) ?? 0;

    private double CompactRowLeadGap(int index) =>
        index >= 0 && index < _rows.Count ? CompactRowLeadGap(_rows[index].Row) : 0;

    /// <summary>The compact first screen: the first row's lead gap above the stack puts its heading on the landing line.</summary>
    private void UpdateCompactLandingPadding()
    {
        if (CompactDetail is null) return;
        var padding = Rows.Padding;
        Rows.Padding = new Thickness(padding.Left, CompactRowLeadGap(0), padding.Right, padding.Bottom);
    }

    /// <summary>Where PinRow scrolls: the row's top, less its lead gap in the compact preview (heading on the landing line).</summary>
    private double? RowPinOffset(int index) =>
        RowTop(index) is { } top ? Math.Max(0, top - CompactRowLeadGap(index)) : null;

    private double RowsViewportHeight => RowsScroller.ViewportHeight > 0 ? RowsScroller.ViewportHeight
        : LayoutV2.Enabled ? LayoutV2.Tokens.LandingViewportHeight
        : CompactMarqueeLayout is { } layout ? layout.CanvasHeight - layout.LandingRowsTop : HomeRowVirtualization.DefaultViewportHeight;

    /// <summary>A row's top in the Rows stack once laid out (what PinRow scrolls to).</summary>
    private double? RowTop(int index) =>
        index >= 0 && index < _rows.Count && Rows.ContainerFromIndex(index) is UIElement container
            ? Math.Max(0, container.TransformToVisual(Rows).TransformPoint(new Windows.Foundation.Point(0, 0)).Y)
            : null;

    private BrowseTreeView CaptureTreeView()
    {
        // The page's focus memory as it was when it started leaving, not after its rows collapsed under the next page.
        if (UsesHomeFocusMemory)
        {
            // Heights keep deferred row placeholders sized. The focus store supplies all return positions.
            var heightsByRow = new Dictionary<string, HomeRowHeight>(StringComparer.Ordinal);
            foreach (var row in _rows) heightsByRow[row.Row.Id] = row.HeightHint;
            return new(null, new Dictionary<string, string>(), new Dictionary<string, double>(), 0, _shownMarquee?.Key, heightsByRow);
        }
        var focus = _departFocus ?? BrowseTreeRestore.Snapshot(_rows, _lastCard);
        _departFocus = null;
        var rowFocus = new Dictionary<string, string>(focus.RowFocus, StringComparer.Ordinal);
        var offsets = new Dictionary<string, double>(StringComparer.Ordinal);
        var heights = new Dictionary<string, HomeRowHeight>(StringComparer.Ordinal);
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            var id = row.Row.Id;
            // An offset still waiting (a row not built, or not laid out yet) is where the rail stands for the viewer.
            if (_pendingRowOffsets is not null && _pendingRowOffsets.TryGetValue(id, out var waiting)) offsets[id] = waiting;
            // The rail view's offset is the model's: exact, never read back from a ScrollViewer.
            else if (TreeModelView(i) is { } view) offsets[id] = view.Offset;
            else if (TreeRailList(i) is { } list
                && ((list.Tag as Rail)?.CaptureSlotOffset() ?? FindChild<ScrollViewer>(list)?.HorizontalOffset) is { } offset)
            {
                offsets[id] = offset;
            }
#if DEBUG_SERVER
            // navlog "rail": what a scrolled (or the focused) slot row is saved at, with the numbers it was read from.
            if (row.SlotLayout is not null && offsets.TryGetValue(id, out var saved) && (saved > 0 || i == _lastCard?.Row))
            {
                if (_pendingRowOffsets?.ContainsKey(id) != true && TreeModelView(i) is { } capturedView)
                    capturedView.DebugNote("capture", $"saved={Rail.Epx(saved)}");
                else if (_pendingRowOffsets?.ContainsKey(id) != true && TreeRailList(i)?.Tag is Rail captured)
                    captured.DebugNote("capture", $"saved={Rail.Epx(saved)}");
                else
                    DebugNavigationHistory.Shared.Add("rail", $"row{i + 1} capture waiting saved={Rail.Epx(saved)}");
            }
#endif
            MeasureRowInnerHeight(i, row);
            heights[id] = row.HeightHint;
        }
#if DEBUG_SERVER
        DebugNavigationHistory.Shared.Add("home", $"capture focus={DebugFocusAddress(focus.Focus)}");
#endif
        return new(focus.Focus, rowFocus, offsets, RowsScroller.VerticalOffset, _shownMarquee?.Key, heights,
            _rows.Select(row => row.Row.Id).ToList());
    }

    /// <summary>A built row's laid-out height without its bottom margin, else the height it holds while it waits.</summary>
    private double MeasureRowInnerHeight(int index, RowView row)
    {
        if (row.IsRealized && Rows.ContainerFromIndex(index) is DependencyObject container
            && VisualTreeHelper.GetChildrenCount(container) > 0
            && VisualTreeHelper.GetChild(container, 0) is FrameworkElement { ActualHeight: > 0 } root)
        {
            row.NoteMeasuredHeight(root.ActualHeight);
        }
        return row.KnownHeight;
    }

    private int ReleaseTreeRows(bool keepArtwork = false)
    {
        var released = 0;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (TreeModelView(i) is { } view) view.Release();
            else if (Rows.ContainerFromIndex(i) is DependencyObject container && FindChild<ListView>(container) is { } list)
            {
                if (list.Tag is Rail rail) rail.Remembered = null;
                list.ItemsSource = null;
            }
            foreach (var card in _rows[i].Cards.OfType<CardView>())
            {
                if (card.Image is not { } image) continue;
                if (keepArtwork && _homeArtworkWindow.Contains(card) && Artwork.TryParkMenuCard(image)) continue;
                if (Artwork.Track(image) is { } resource) released += resource.Release().Images;
            }
            _rows[i].LastFocused = null;
            _rows[i].PendingFocusKey = null;
            _rows[i].Cards.Clear();
        }
        _homeArtworkWindow.Clear();
        Rows.ItemsSource = null;
        _rows.Clear();
        _lastCard = null;
        _shownMarquee = _pendingMarquee = null;
        return released;
    }

    private ListView? TreeRailList(int index) =>
        Rows.ContainerFromIndex(index) is DependencyObject container ? FindChild<ListView>(container) : null;

    /// <summary>
    /// The page starts leaving: every slot row's snapshot is the offset the viewer saw (Rail.Depart). As focus leaves a
    /// row its virtualizing panel can re-estimate the extent and move the ScrollViewer (0.2.884: one card width).
    /// </summary>
    private void DepartRails()
    {
        if (UsesHomeFocusMemory) return;
        if (_departFocus is null && _isLoaded)
        {
            _departFocus = BrowseTreeRestore.Snapshot(_rows, _lastCard);
#if DEBUG_SERVER
            DebugNavigationHistory.Shared.Add("home", $"depart focus={DebugFocusAddress(_departFocus.Focus)}");
#endif
        }
        for (var i = 0; i < _rows.Count; i++)
            if (TreeRailList(i)?.Tag is Rail rail) rail.Depart();
    }

#if DEBUG_SERVER
    /// <summary>A return target for navlog "home" lines: row and card numbers only, never an id.</summary>
    private static string DebugFocusAddress(BrowseReturnTarget? target) =>
        target is null ? "-" : $"row{target.SectionIndex + 1} card{target.ItemIndex}";

    /// <summary>Card containers XAML has created across Home's rails (the Home return breakdown's "containers").</summary>
    private int DebugCardContainers()
    {
        var count = 0;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (TreeModelView(i) is { } view) count += view.Containers.Count();
            else if (TreeRailList(i)?.ItemsPanelRoot is { } panel) count += panel.Children.Count;
        }
        return count;
    }
#endif
}
