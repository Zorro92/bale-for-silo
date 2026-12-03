using Bale.Core.Browse;
using Windows.System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

/// <summary>
/// How every horizontal rail behaves on Silo's TV apps (TvMediaRow, TvSeasonPicker,
/// TvDetailEpisodeRail, TvCastCrewSection), in one place so each page doesn't re-solve it:
/// <list type="bullet">
/// <item>Left/Right never leave the rail. At either end nothing happens (the ListView would
/// otherwise hand focus to whatever sits nearest on screen, in another row).</item>
/// <item>Focus entering the rail from outside lands on the item it should (the remembered card, or
/// the selected season chip) instead of the one nearest on screen (Compose's focusRestorer and
/// <c>focusProperties { enter = … }</c>).</item>
/// <item>With <see cref="Pin"/>, the focused card slides to the rail's start padding
/// (tvRailPinOnFocus); with <see cref="Center"/>, it stays in the middle; otherwise the rail scrolls just enough to show it.</item>
/// <item>The rail's own bring-into-view stops at the rail, so Left/Right never scroll the page
/// vertically. Pages place rails vertically themselves (row pinning, section anchors) from
/// <see cref="Entered"/>.</item>
/// </list>
/// Works with any ItemsControl: containers are found among <c>ItemsPanelRoot.Children</c> (under
/// Native AOT <c>ContainerFromIndex</c> returns nothing for these lists).
/// </summary>
internal sealed class Rail
{
    private readonly ItemsControl _list;
    private readonly RailScrollState _scrollState = new();
    private ScrollViewer? _scroller;
    private UIElement? _scrollContent;
    private bool _pin = true;
    private bool _center;
    private RailSlotLayout? _slotLayout;
    private double? _unloadedSlotOffset;

    /// <summary>Where the rail put a slot row, apart from what its ScrollViewer reports (RailSlotPlace).</summary>
    private readonly RailSlotPlace _place = new();
    private readonly RailSlotHold _hold = new();
    private bool _watchingHold;
    private int _heldQuietPasses;

    /// <summary>Drift repairs since the viewer or the rail last moved the row: a panel that keeps re-estimating is left be.</summary>
    private int _driftRepairs;
    private const int MaxDriftRepairs = 3;
    private bool _hasFocus;
    private bool _preserveHorizontalOffset;

    private Rail(ItemsControl list)
    {
        _list = list;
        list.PreviewKeyDown += OnPreviewKeyDown;
        list.GettingFocus += OnGettingFocus;
        list.GotFocus += OnGotFocus;
        list.LostFocus += OnLostFocus;
        list.BringIntoViewRequested += (_, args) => args.Handled = true;
        list.Loaded += (_, _) =>
        {
            // A cached page is back: the row moves with focus again (and is put back on its slot if the panel moved it).
            _place.Back();
            _driftRepairs = 0;
            Scroller();
        };
        list.Unloaded += (_, _) =>
        {
            // Home may take its tree snapshot after the child list has unloaded.
            if (!UsesFocusMemory && _slotLayout is not null && _scroller is { } scroller)
                _unloadedSlotOffset = _place.Snapshot(_hold.Saved, scroller.HorizontalOffset);
            StopWatchingHold();
            ReleaseScroller();
            _hasFocus = false;
        };
    }

    public static Rail Attach(ItemsControl list) => new(list);

#if DEBUG_SERVER
    internal Func<bool>? FocusMemoryEnabled { get; set; }

    internal ItemsPanelTemplate? MeasuredItemsPanel { get; set; }
    private FrameworkElement? _measuredScrollContent;

    internal bool PlaceStoredOffset(double offset, bool returning = false)
    {
        if (Scroller() is not { ViewportWidth: > 0 } scroller) return false;
        if (_slotLayout is { } layout && MeasuredItemsPanel is { } panel)
        {
            var count = _list.Items.Count;
            var extent = Math.Max(scroller.ViewportWidth, layout.ExtentWidth(count));
            var extentReady = Math.Abs(scroller.ExtentWidth - extent) < RailSlotLayout.OffsetTolerance;
            var nearEnd = offset > 0 && offset >= layout.MaxOffset(count) - layout.Pitch;
            if (!ReferenceEquals(_list.ItemsPanel, panel) && nearEnd && (returning || !extentReady))
            {
                // Home rails have at most twenty media cards and Explore all. At the end, replace
                // the virtual estimate with their actual layout before allowing the focus move.
                ResetSlotPosition();
                _list.ItemsPanel = panel;
                return false;
            }
            if (ReferenceEquals(_list.ItemsPanel, panel))
            {
                // The stock measured panel on Xbox reports the items and left inset but can omit
                // the trailing inset. Size the scroll content itself so the last slot can reach its stop.
                if (scroller.Content is not FrameworkElement content) return false;
                _measuredScrollContent = content;
                if (content.Width != extent)
                {
                    ResetSlotPosition();
                    content.Width = extent;
                    return false;
                }
                if (!extentReady) return false;
            }
        }
        if (!TrySetSlotOffset(scroller, offset)) return false;
        return Math.Abs(scroller.HorizontalOffset - offset) < RailSlotLayout.OffsetTolerance;
    }

    internal void ClearMeasuredPanel()
    {
        _measuredScrollContent?.ClearValue(FrameworkElement.WidthProperty);
        _measuredScrollContent = null;
        if (MeasuredItemsPanel is { } panel && ReferenceEquals(_list.ItemsPanel, panel))
            _list.ClearValue(ItemsControl.ItemsPanelProperty);
    }

    private bool UsesFocusMemory => FocusMemoryEnabled?.Invoke() == true;
#else
    private bool UsesFocusMemory => false;
#endif

    /// <summary>Slide the focused item to the rail's start padding (cards), or only reveal it (chips).</summary>
    public bool Pin
    {
        get => _pin;
        set
        {
            if (_pin == value) return;
            _pin = value;
            ApplyScrollOwnership();
        }
    }

    /// <summary>With <see cref="Pin"/> off, keep the focused item in the middle of the rail (TvSeasonPicker); the ends stay clamped.</summary>
    public bool Center
    {
        get => _center;
        set
        {
            if (_center == value) return;
            _center = value;
            ApplyScrollOwnership();
        }
    }

    /// <summary>Opt-in whole-slot scrolling: walks across visible slots, then shifts by one pitch so start and end align.</summary>
    public RailSlotLayout? SlotLayout
    {
        get => _slotLayout;
        set
        {
            if (_slotLayout == value) return;
            _slotLayout = value;
            ResetSlotPosition();
            ApplyScrollOwnership();
        }
    }

    internal void ResetSlotPosition()
    {
        _unloadedSlotOffset = null;
        _place.Clear();
        _driftRepairs = 0;
        ReleaseHold();
        _scrollState.Reset();
    }

    /// <summary>The item focus last sat on; where focus returns when it comes back to the rail.</summary>
    public object? Remembered { get; set; }

    /// <summary>Overrides <see cref="Remembered"/> on entry, e.g. the selected season.</summary>
    public Func<object?>? EntryItem { get; set; }

    /// <summary>An item took focus: its container and its data.</summary>
    public event Action<Control, object>? ItemFocused;

    /// <summary>Focus came into the rail from outside it.</summary>
    public event Action? Entered;

    /// <summary>Left (-1) or Right (+1) was pressed at that end of the rail; focus stays put.</summary>
    public event Action<int>? EdgeReached;

    public ItemsControl List => _list;

    /// <summary>
    /// Wires scroll ownership and the scroll content's BringIntoView suppression (b57821c) now, as the list's next Loaded
    /// or first focus would. Home attaches a waiting row's rail after its ListView loaded, once the row is built.
    /// </summary>
    internal void EnsureScroller() => Scroller();

    /// <summary>
    /// Focus the entry item. Vertical moves can keep the row's offset instead of re-pinning its
    /// remembered card; ordinary entry and Left/Right retain the shared positioning behavior.
    /// </summary>
    public bool Focus(FocusState state = FocusState.Programmatic, bool preserveHorizontalOffset = false)
    {
        // A virtualized entry item may need another layout. Do not replace a remembered vertical
        // target with whichever container happens to be realized while the row is being revealed.
        if (preserveHorizontalOffset && (EntryItem?.Invoke() ?? Remembered) is { } item)
        {
            return FocusItem(item, state, preserveHorizontalOffset: true);
        }

        return FocusControl(Target() ?? _list, state, preserveHorizontalOffset);
    }

    /// <summary>Focus <paramref name="item"/>, when its container exists.</summary>
    public bool FocusItem(object item, FocusState state = FocusState.Programmatic, bool preserveHorizontalOffset = false) =>
        FocusableIn(ContainerFor(item)) is { } target && FocusControl(target, state, preserveHorizontalOffset);

    /// <summary>
    /// Scrolls a virtualized <paramref name="item"/> into view so the next layout realizes its container; a no-op
    /// when it already has one. A focus retry cannot realize a card the row has scrolled away from on its own.
    /// </summary>
    public void Reveal(object item)
    {
        if (ContainerFor(item) is not null || _list is not ListViewBase view || !view.Items.Contains(item))
        {
            return;
        }

        if (_slotLayout is { } layout && Scroller() is { } scroller)
        {
            var currentOffset = SlotOffsetNow(scroller);
            TrySetSlotOffset(scroller, layout.ScrollOffset(view.Items.IndexOf(item), view.Items.Count, currentOffset));
        }
        else if (_slotLayout is null)
        {
            view.ScrollIntoView(item, ScrollIntoViewAlignment.Leading);
        }
    }

    /// <summary>
    /// Pins <paramref name="item"/> once the next layout has placed its container. Focusing a card that already has
    /// focus raises no GotFocus, so a card moved within the rail (Continue Watching after playback) is not re-pinned.
    /// </summary>
    public void PinAfterLayout(object item)
    {
        void OnLayout(object? sender, object e)
        {
            _list.LayoutUpdated -= OnLayout;
            if (ContainerFor(item) is not FrameworkElement element) return;
            if (_slotLayout is { } slotLayout)
            {
                // A row still held at a return's offset gets there on its own (WatchHold); a leaving page's rows stay put.
                if (_hold.Saved is null && !_place.Leaving) ScrollToSlot(element, slotLayout);
            }
            else if (Pin) PinToStart(element);
            else if (Center) CenterOn(element);
        }
        _list.LayoutUpdated += OnLayout;
    }

    /// <summary>
    /// Explicit first-card entry resets the offset without a sideways animation. Do not fall back
    /// to the first realized container: a scrolled/virtualized rail may not have card zero yet.
    /// Call through FocusRetry, just like other entry moves.
    /// </summary>
    public bool FocusFirst(FocusState state = FocusState.Programmatic)
    {
        if (_list.Items.Count == 0) return false;
        var first = _list.Items[0];
        Remembered = first;
        ReleaseHold();
        if (Scroller() is { } scroller)
        {
            // A slot rail can still be on its way to another offset (a jump not laid out yet): 0 replaces it.
            if (_slotLayout is not null) TrySetSlotOffset(scroller, 0);
            else if (scroller.HorizontalOffset != 0 || _scrollState.IsAnimating) scroller.ChangeView(0, null, null, disableAnimation: true);
        }

        var entry = EntryItem;
        EntryItem = () => first;
        try
        {
            return FocusItem(first, state, preserveHorizontalOffset: true);
        }
        finally
        {
            EntryItem = entry;
        }
    }

    private bool FocusControl(Control target, FocusState state, bool preserveHorizontalOffset)
    {
        var previous = _preserveHorizontalOffset;
        _preserveHorizontalOffset |= preserveHorizontalOffset;
        try
        {
            return target.Focus(state);
        }
        finally
        {
            _preserveHorizontalOffset = previous;
        }
    }

    private Control? Target()
    {
        var item = EntryItem?.Invoke() ?? Remembered;
        return FocusableIn(item is null ? null : ContainerFor(item)) ?? FocusableIn(Containers().FirstOrDefault());
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var step = e.Key switch
        {
            VirtualKey.Left or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadLeftThumbstickLeft => -1,
            VirtualKey.Right or VirtualKey.GamepadDPadRight or VirtualKey.GamepadLeftThumbstickRight => 1,
            _ => 0,
        };
        if (step == 0 || ContainerOf(e.OriginalSource as DependencyObject) is not { } container)
        {
            return;
        }

        if (!PrepareHorizontalStep(step, e.KeyStatus.WasKeyDown))
        {
            e.Handled = true;
            return;
        }

        var index = _list.IndexFromContainer(container);
        if ((step < 0 && index == 0) || (step > 0 && index == _list.Items.Count - 1))
        {
            e.Handled = true;
            EdgeReached?.Invoke(step);
        }
    }

    internal bool PrepareHorizontalStep(int step, bool wasKeyDown)
    {
        // The viewer moves along the row: a return's held offset no longer decides where it stands, and a page whose
        // departure never happened (input only reaches a page on screen) is live again.
        ReleaseHold();
        _place.Back();
        _driftRepairs = 0;

        // Layout.kt / tvRailPinOnFocus gates only horizontal input. WasKeyDown keeps a new
        // press responsive, including on entry from another row; never delay or replay a repeat.
        var now = Environment.TickCount64;
        if (_scrollState.ShouldDrop(step, wasKeyDown, now)) return false;
        _scrollState.Stepped(now, wasKeyDown);
        return true;
    }

#if DEBUG_SERVER
    internal object? ItemAtSource(DependencyObject? source) =>
        ContainerOf(source) is { } container ? ItemOf(container) : null;

    internal bool FocusRoutedItem(object item)
    {
        // The map has already resolved the entry rule. Its exact target also wins in GettingFocus.
        var previous = EntryItem;
        EntryItem = () => item;
        try { return FocusItem(item, FocusState.Keyboard); }
        finally { EntryItem = previous; }
    }
#endif

    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        // Runs inside the focus engine: nothing here may throw.
        try
        {
            if (UsesFocusMemory || IsInside(args.OldFocusedElement) || !IsInside(args.NewFocusedElement)
                || Target() is not { } target || ReferenceEquals(target, args.NewFocusedElement))
            {
                return;
            }

            args.TrySetNewFocusedElement(target);
        }
        catch (Exception ex)
        {
            Log.Error("Rail entry focus", ex);
        }
    }

    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ContainerOf(e.OriginalSource as DependencyObject) is not { } container || ItemOf(container) is not { } item)
            {
                return;
            }

            var entered = !_hasFocus;
            _hasFocus = true;
            if (UsesFocusMemory) return;
            Remembered = item;
            if (!_preserveHorizontalOffset && container is FrameworkElement element)
            {
                if (_slotLayout is { } slotLayout)
                {
                    // GotFocus is raised after the focus change. A row holding a return's saved offset is not scrolled by
                    // focus landing in it on the way (Windows' first pick, a redirect), and a focus a later move has already
                    // overtaken must not take the row to its card.
                    if (_hold.Saved is null && !_place.Leaving && HasFocusWithin(element)) ScrollToSlot(element, slotLayout);
                }
                else if (Pin) PinToStart(element);
                else if (Center) CenterOn(element);
            }

            ItemFocused?.Invoke(e.OriginalSource as Control ?? (Control)container, item);
            if (entered)
            {
                Entered?.Invoke();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Rail focus", ex);
        }
    }

    private void OnLostFocus(object sender, RoutedEventArgs e)
    {
        // LostFocus also fires when focus moves between items; only leaving the rail counts.
        _hasFocus = IsInside(FocusManager.GetFocusedElement() as DependencyObject);
    }

    private void ScrollToSlot(FrameworkElement container, RailSlotLayout layout)
    {
        if (Scroller() is not { } scroller)
        {
            return;
        }

        var index = _list.IndexFromContainer(container);
        if (index < 0)
        {
            return;
        }

        // Step from the slot the rail put the row at, never from what the ScrollViewer reports: a jump not laid out yet
        // still reports the old offset, and the panel moves the offset when its estimated extent changes.
        var currentOffset = SlotOffsetNow(scroller);
        var target = layout.ScrollOffset(index, _list.Items.Count, currentOffset);
        if (target > scroller.ScrollableWidth + RailSlotLayout.OffsetTolerance) return;
        if (target == currentOffset)
        {
            // Already the row's slot: puts it back there if the panel moved it meanwhile.
            TrySetSlotOffset(scroller, target);
            return;
        }

        _place.Put(target);
        _driftRepairs = 0;
        // A quick reversal can send the current animation back to where the viewport still is.
        if (Math.Abs(target - scroller.HorizontalOffset) < 1) TrySetSlotOffset(scroller, target);
        else ScrollTo(scroller, target);
    }

    /// <summary>The row's slot offset: where the rail put it (RailSlotPlace), else a scroll on its way, else the reported one.</summary>
    private double SlotOffsetNow(ScrollViewer scroller) => _place.Slot ?? _scrollState.TargetOffset ?? scroller.HorizontalOffset;

    /// <summary>
    /// Where the row stands for the viewer, on its whole-slot grid: fixed when the page started leaving
    /// (<see cref="Depart"/>); else a return's held offset, else the slot the rail last put it at (including a scroll
    /// navigation interrupted, or a jump not laid out yet), else where it last came to rest on screen, else its offset.
    /// </summary>
    internal double? CaptureSlotOffset()
    {
        if (_slotLayout is not { } layout) return null;
        if (_place.Leaving) return _place.Snapshot(_hold.Saved, null);
        return (_place.Snapshot(_hold.Saved, _scroller?.HorizontalOffset) ?? _unloadedSlotOffset) is { } offset
            ? layout.SnapOffset(_list.Items.Count, offset)
            : null;
    }

    /// <summary>
    /// The page starts leaving (Detail, the player, another screen): the row's snapshot is taken now, where the viewer
    /// last saw it, and nothing moves the row until the page is back (Loaded) or input reaches it again. While the page
    /// goes, focus leaves the row and the virtualizing panel re-estimates its extent and moves the ScrollViewer: 0.2.884
    /// saw 1404 → 1316 there, which a focus restore then took to 1296, and saved that.
    /// </summary>
    internal void Depart()
    {
        if (_slotLayout is null || _place.Leaving) return;
        var snapshot = CaptureSlotOffset();
        _place.Depart(snapshot);
        StopWatchingHold();
#if DEBUG_SERVER
        DebugNote("depart", $"saved={Epx(snapshot)}");
#endif
    }

    /// <summary>
    /// Home's return: puts a rebuilt row back on its saved whole-slot offset, exactly while the remembered card shows there
    /// (RailSlotLayout.RestoreOffset), and holds it (RailSlotHold) until it shows there and focus has come back on purpose
    /// (<see cref="ReleaseSlotHold"/>), or the viewer moves along it: focus landing in the row on the way does not scroll
    /// it, and each layout asks for the offset again until the row shows it. False while the row cannot hold the offset
    /// yet (items or measured extent still short), unless forced.
    /// </summary>
    internal bool TryRestoreSlotOffset(ScrollViewer scroller, double savedOffset, object? remembered, bool force)
    {
        if (_slotLayout is not { } layout) return true;
        var index = remembered is null ? -1 : _list.Items.IndexOf(remembered);
        var offset = layout.RestoreOffset(savedOffset, index, _list.Items.Count, scroller.ScrollableWidth, force);
#if DEBUG_SERVER
        DebugNote(offset is null ? "restore wait" : force ? "restore forced" : "restore", $"saved={Epx(savedOffset)} card={index} to={Epx(offset)}");
#endif
        if (offset is not { } target) return false;
        if (_hold.Saved != savedOffset) _hold.Hold(savedOffset);
        WatchHold();
        return TrySetSlotOffset(scroller, target) || force;
    }

    /// <summary>
    /// Whether the row shows the offset a return holds, laid out and still (true when none is held); asks for it again if
    /// something moved the row meanwhile. The return focuses its card only then, on a container no later scroll moves.
    /// </summary>
    internal bool SlotSettled(object? remembered) => _hold.Saved is null || HeldOffsetShows(remembered);

    /// <summary>
    /// Focus came back to a held row on purpose. Its focus moves scroll it as usual once it shows the held offset; until
    /// then the row keeps asking for it, so a jump that came up short (its extent not measured to the end yet) still ends
    /// on the saved offset.
    /// </summary>
    internal void ReleaseSlotHold()
    {
        if (_hold.Saved is null) return;
        _hold.ReturnFocus(HeldOffsetShows(Remembered));
#if DEBUG_SERVER
        DebugNote(_hold.Saved is null ? "focus back released" : "focus back held", string.Empty);
#endif
        if (_hold.Saved is null) StopWatchingHold();
        else WatchHold();
    }

    private bool HeldOffsetShows(object? remembered)
    {
        // A leaving page's rows stay where the viewer left them.
        if (_place.Leaving || _slotLayout is not { } layout || Scroller() is not { } scroller) return true;
        var index = remembered is null ? -1 : _list.Items.IndexOf(remembered);
        if (_hold.Target(layout, index, _list.Items.Count) is not { } target) return true;
        if (RailSlotHold.Shows(scroller.HorizontalOffset, target, _scrollState.IsAnimating)) return true;
        // A jump stays the destination until ViewChanged. One ScrollViewer clamped to the offset it already had (extent
        // still short of the end) changes nothing and reports nothing: after a few quiet passes, ask for it again.
        if (_heldQuietPasses >= RailSlotHold.QuietPasses && !_scrollState.IsAnimating)
        {
            _scrollState.Reset();
            _heldQuietPasses = 0;
        }
        TrySetSlotOffset(scroller, target);
        return false;
    }

    private void WatchHold()
    {
        if (_watchingHold) return;
        _watchingHold = true;
        _list.LayoutUpdated += OnHeldLayout;
    }

    private void StopWatchingHold()
    {
        if (!_watchingHold) return;
        _watchingHold = false;
        _list.LayoutUpdated -= OnHeldLayout;
    }

    private void ReleaseHold()
    {
        _hold.Release();
        StopWatchingHold();
    }

    /// <summary>Each layout while held: ask for the offset until the row shows it, and let go once focus is back too.</summary>
    private void OnHeldLayout(object? sender, object e)
    {
        try
        {
            _heldQuietPasses++;
            var step = _hold.Layout(_hold.Saved is not null && HeldOffsetShows(Remembered));
#if DEBUG_SERVER
            DebugNote(step switch
            {
                HeldLayout.Waiting => "held waiting",
                HeldLayout.Settled => "held settled",
                HeldLayout.Released => "held released",
                _ => "held gave up",
            }, string.Empty);
#endif
            if (step != HeldLayout.Waiting) StopWatchingHold();
        }
        catch (Exception ex)
        {
            StopWatchingHold();
            Log.Error("Rail held offset", ex);
        }
    }

    private bool TrySetSlotOffset(ScrollViewer scroller, double offset)
    {
        // An unmeasured extent would make ChangeView clamp at an intermediate offset. Try again after layout.
        if (offset > scroller.ScrollableWidth + RailSlotLayout.OffsetTolerance) return false;
        var pending = _scrollState.TargetOffset;
        // Rails never scroll vertically. A non-virtualizing panel (MeasuredHomeRail) lets a focus bring-into-view move
        // the ScrollViewer down by the top padding, which clips the focus ring flat at the card's top (0.2.935).
        var level = scroller.VerticalOffset == 0;
        var there = Math.Abs(scroller.HorizontalOffset - offset) < RailSlotLayout.OffsetTolerance && level;
        if ((pending is { } destination && Math.Abs(destination - offset) < RailSlotLayout.OffsetTolerance)
            || (there && pending is null && !_scrollState.IsAnimating))
        {
            _place.Put(offset);
            return true;
        }
        if (!scroller.ChangeView(offset, 0, null, disableAnimation: true)) return false;
        _place.Put(offset);
        _heldQuietPasses = 0;
        // ScrollViewer reports a jump only once laid out: until then the destination is where the rail stands, or a focus
        // in between would step from the old offset (0.2.882: a rebuilt Home rail at 0 sent the end card to slot 8).
        if (there) _scrollState.Reset();
        else _scrollState.Jump(offset);
        return true;
    }

    /// <summary>Focus is on <paramref name="container"/> or inside it now (GotFocus is raised after the change).</summary>
    internal static bool HasFocusWithin(DependencyObject container)
    {
        for (var node = FocusManager.GetFocusedElement() as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, container)) return true;
        }

        return false;
    }

    private void PinToStart(FrameworkElement container)
    {
        if (Scroller() is not { } scroller)
        {
            return;
        }

        var index = _list.IndexFromContainer(container);
        var x = index == 0 ? 0 : container.TransformToVisual(scroller).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        var padding = _list is Control control ? control.Padding.Left : 0;
        ScrollTo(scroller, RailScrollState.PinStartOffset(index, scroller.HorizontalOffset, x, padding));
    }

    private void CenterOn(FrameworkElement container)
    {
        if (Scroller() is not { } scroller)
        {
            return;
        }

        var x = container.TransformToVisual(scroller).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        ScrollTo(scroller, scroller.HorizontalOffset + x + container.ActualWidth / 2 - scroller.ViewportWidth / 2);
    }

    private void ScrollTo(ScrollViewer scroller, double offset)
    {
        if (_scrollState.Begin(scroller.HorizontalOffset, offset, scroller.ScrollableWidth, Environment.TickCount64) is not { } target) return;
        if (!scroller.ChangeView(target, null, null)) _scrollState.Reset();
    }

    private bool OwnsHorizontalScroll => _pin || _center || _slotLayout is not null;

    private void ApplyScrollOwnership()
    {
        if (_scroller is not null)
        {
            _scroller.BringIntoViewOnFocusChange = !OwnsHorizontalScroll;
        }
    }

    private void OnScrollContentBringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs args)
    {
        // When Rail owns horizontal scrolling (Pin/Center), suppress the ListView's internal
        // ScrollViewer bring-into-view so returning left to index 0 cannot align the item's left
        // edge to viewport x=0 (offset = Padding.Left) instead of restoring offset 0 (ContentInset).
        if (OwnsHorizontalScroll)
        {
            args.Handled = true;
        }
    }

    private ScrollViewer? Scroller()
    {
        var scroller = FindChild<ScrollViewer>(_list);
        if (ReferenceEquals(scroller, _scroller)) return _scroller;
        ReleaseScroller();
        _scroller = scroller;
        if (scroller is not null)
        {
            _unloadedSlotOffset = null;
            scroller.ViewChanging += OnViewChanging;
            scroller.ViewChanged += OnViewChanged;
            ApplyScrollOwnership();
            if (scroller.Content is UIElement content)
            {
                _scrollContent = content;
                content.BringIntoViewRequested += OnScrollContentBringIntoViewRequested;
            }
        }
        return scroller;
    }

    private void OnViewChanging(object? sender, ScrollViewerViewChangingEventArgs e)
    {
        _heldQuietPasses = 0;
        if (sender is ScrollViewer scroller) _scrollState.ViewChanging(scroller.HorizontalOffset, e.FinalView.HorizontalOffset);
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        _heldQuietPasses = 0;
        _scrollState.ViewChanged(e.IsIntermediate, Environment.TickCount64);
        if (UsesFocusMemory || e.IsIntermediate || _slotLayout is null || sender is not ScrollViewer scroller || !_list.IsLoaded) return;
#if DEBUG_SERVER
        // bale-debug.sh scroll-row parks this row off its slot on purpose; don't repair that drift.
        if (DebugParkedScroller is { } parked && parked.TryGetTarget(out var held) && ReferenceEquals(held, scroller)) return;
#endif
        // The panel moved the row off the slot the rail put it at (its estimated extent changed as focus came or went):
        // put it back once the extent allows, as a return's hold does, so the row stays on its grid. Ignored while the
        // page leaves (RailSlotPlace.Rested): its snapshot is already taken.
        if (_place.Rested(scroller.HorizontalOffset) && _hold.Saved is null && _place.Slot is { } slot
            && _driftRepairs++ < MaxDriftRepairs)
        {
#if DEBUG_SERVER
            DebugNote("drift", $"slot={Epx(slot)}");
#endif
            _hold.Hold(slot);
            _hold.ReturnFocus(shows: false);
            WatchHold();
        }
    }

    private void ReleaseScroller()
    {
        if (_scrollContent is { } content)
        {
            content.BringIntoViewRequested -= OnScrollContentBringIntoViewRequested;
        }
        _scrollContent = null;
        if (_scroller is { } scroller)
        {
            scroller.ViewChanging -= OnViewChanging;
            scroller.ViewChanged -= OnViewChanged;
        }
        _scroller = null;
        _scrollState.Reset();
    }

    private IEnumerable<DependencyObject> Containers() =>
        _list.ItemsPanelRoot?.Children.Cast<DependencyObject>() ?? [];

    /// <summary>
    /// The item's live container. Ask the list, not the panel: a recycled container keeps its last Content, so after a
    /// Move (Continue Watching after playback) a scan found a stale container and focus fell to a neighbour.
    /// </summary>
    private DependencyObject? ContainerFor(object item) =>
        _list.ContainerFromItem(item) is DependencyObject container && Containers().Contains(container)
            ? container
            : null;

    private object? ItemOf(DependencyObject container)
    {
        // Non-card action rows can declare their Buttons directly in XAML. A UIElement item is
        // its own container; its Content is the icon/label, not the rail's item identity.
        if (_list.Items.Contains(container)) return container;
        return container switch
        {
            ContentControl control => control.Content,
            ContentPresenter presenter => presenter.Content,
            FrameworkElement element => element.DataContext,
            _ => null,
        };
    }

    /// <summary>The container itself when it takes focus (ListViewItem), else its first focusable child (a chip's button).</summary>
    private static Control? FocusableIn(DependencyObject? container) => container switch
    {
        null => null,
        Control { IsTabStop: true } control => control,
        _ => FocusManager.FindFirstFocusableElement(container) as Control,
    };

    /// <summary>The direct child of the items panel that holds <paramref name="element"/>.</summary>
    private DependencyObject? ContainerOf(DependencyObject? element)
    {
        var panel = _list.ItemsPanelRoot;
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (panel is not null && ReferenceEquals(VisualTreeHelper.GetParent(node), panel))
            {
                return node;
            }
        }

        return null;
    }

    private bool IsInside(DependencyObject? element)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, _list))
            {
                return true;
            }
        }

        return false;
    }

#if DEBUG_SERVER
    /// <summary>The scroller bale-debug.sh scroll-row has parked between cards (DebugServer.ScrollRow.cs), or null.</summary>
    internal static WeakReference<ScrollViewer>? DebugParkedScroller { get; set; }

#endif
    internal static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
            {
                return match;
            }

            if (FindChild<T>(child) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }

#if DEBUG_SERVER
    /// <summary>Names the rail in navlog "rail" lines (Home and library rows: their row number).</summary>
    internal string DebugName { get; set; } = "rail";

    private string? _debugLastNote;

    /// <summary>A slot rail's numbers (epx) for navlog "rail" lines: never a title, id or URL.</summary>
    internal string DebugSlotState()
    {
        var scroller = _scroller ?? FindChild<ScrollViewer>(_list);
        var count = _list.Items.Count;
        return $"items={count} offset={Epx(scroller?.HorizontalOffset)} slot={Epx(_place.Slot)} target={Epx(_scrollState.TargetOffset)}"
            + $" held={Epx(_hold.Saved)} rest={Epx(_place.Resting)} sw={Epx(scroller?.ScrollableWidth)}"
            + $" extent={Epx(scroller?.ExtentWidth)} expect={Epx(_slotLayout?.ExtentWidth(count))} viewport={Epx(scroller?.ViewportWidth)}"
            + (_place.Leaving ? " leaving" : string.Empty) + " " + DebugPanelState();
    }

    /// <summary>
    /// The items panel as laid out: its width, realized and recycled containers, the first and last realized item with
    /// their edges, and up to three containers whose slot (width and margins) is not one pitch.
    /// </summary>
    private string DebugPanelState()
    {
        try
        {
            if (_list.ItemsPanelRoot is not Panel panel) return "panel=-";
            var geometry = $"kind={panel.GetType().Name}";
            if (Scroller() is { } sv)
            {
                geometry += $" voff={Epx(sv.VerticalOffset)} vext={Epx(sv.ExtentHeight)}/{Epx(sv.ViewportHeight)}";
                if (sv.Content is FrameworkElement presenter)
                    geometry += $" presenter={Epx(presenter.ActualWidth)}x{Epx(presenter.ActualHeight)}";
            }
            int realized = 0, parked = 0, first = int.MaxValue, last = -1;
            double firstStart = 0, lastEnd = 0;
            var odd = new List<string>();
            foreach (var child in panel.Children)
            {
                if (child is not FrameworkElement element) continue;
                var index = _list.IndexFromContainer(element);
                if (index < 0)
                {
                    parked++;
                    continue;
                }

                realized++;
                if (realized == 1)
                    geometry += $" c0y={Epx(element.TransformToVisual(panel).TransformPoint(new Windows.Foundation.Point(0, 0)).Y)} c0h={Epx(element.ActualHeight)}";
                var start = element.TransformToVisual(panel).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
                var slot = element.ActualWidth + element.Margin.Left + element.Margin.Right;
                if (index < first) (first, firstStart) = (index, start);
                if (index > last) (last, lastEnd) = (index, start + slot);
                if (_slotLayout is { } layout && Math.Abs(slot - layout.Pitch) >= 0.5 && odd.Count < 3) odd.Add($"{index}:{Epx(slot)}");
            }

            var edges = realized == 0 ? "first=- last=-" : $"first={first}@{Epx(firstStart)} last={last}@{Epx(lastEnd)}";
            return $"{geometry} panel={Epx(panel.ActualWidth)}x{Epx(panel.ActualHeight)} realized={realized} parked={parked} {edges}"
                + (odd.Count > 0 ? " odd=" + string.Join(",", odd) : string.Empty);
        }
        catch (Exception ex)
        {
            return $"panel=? ({ex.GetType().Name})";
        }
    }

    /// <summary>A Home return step of this slot rail with its numbers (navlog "rail" and the log), once per distinct line.</summary>
    internal void DebugNote(string step, string detail)
    {
        var line = $"{DebugName} {step}{(detail.Length > 0 ? " " + detail : string.Empty)} {DebugSlotState()}";
        if (line == _debugLastNote) return;
        _debugLastNote = line;
        DebugNavigationHistory.Shared.Add("rail", line);
        Log.Info("Rail: " + line);
    }

    internal static string Epx(double? value) =>
        value is { } epx ? epx.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "-";
#endif
}
