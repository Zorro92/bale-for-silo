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
        list.Loaded += (_, _) => { Scroller(); };
        list.Unloaded += (_, _) =>
        {
            // Home may take its tree snapshot after the child list has unloaded.
            if (_slotLayout is not null && _scroller is { } scroller)
                _unloadedSlotOffset = _scrollState.TargetOffset ?? scroller.HorizontalOffset;
            ReleaseScroller();
            _hasFocus = false;
        };
    }

    public static Rail Attach(ItemsControl list) => new(list);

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
            _unloadedSlotOffset = null;
            _scrollState.Reset();
            ApplyScrollOwnership();
        }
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
            var currentOffset = _scrollState.TargetOffset ?? scroller.HorizontalOffset;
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
            if (_slotLayout is { } slotLayout) ScrollToSlot(element, slotLayout);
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
        if (Scroller() is { } scroller && (scroller.HorizontalOffset != 0 || _scrollState.IsAnimating))
        {
            if (_slotLayout is not null) _scrollState.Reset();
            scroller.ChangeView(0, null, null, disableAnimation: true);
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

        // Layout.kt / tvRailPinOnFocus gates only horizontal input. WasKeyDown keeps a new
        // press responsive, including on entry from another row; never delay or replay a repeat.
        var now = Environment.TickCount64;
        if (_scrollState.ShouldDrop(step, e.KeyStatus.WasKeyDown, now))
        {
            e.Handled = true;
            return;
        }
        _scrollState.Stepped(now, e.KeyStatus.WasKeyDown);

        var index = _list.IndexFromContainer(container);
        if ((step < 0 && index == 0) || (step > 0 && index == _list.Items.Count - 1))
        {
            e.Handled = true;
            EdgeReached?.Invoke(step);
        }
    }

    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        // Runs inside the focus engine: nothing here may throw.
        try
        {
            if (IsInside(args.OldFocusedElement) || !IsInside(args.NewFocusedElement)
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
            Remembered = item;
            if (!_preserveHorizontalOffset && container is FrameworkElement element)
            {
                if (_slotLayout is { } slotLayout) ScrollToSlot(element, slotLayout);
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

        var currentOffset = _scrollState.TargetOffset ?? scroller.HorizontalOffset;
        var target = layout.ScrollOffset(index, _list.Items.Count, currentOffset);
        if (target == currentOffset || target > scroller.ScrollableWidth) return;
        // A quick reversal can send the current animation back to where the viewport still is.
        if (Math.Abs(target - scroller.HorizontalOffset) < 1) TrySetSlotOffset(scroller, target);
        else ScrollTo(scroller, target);
    }

    /// <summary>Save the slot the row was moving toward if navigation interrupted its animation.</summary>
    internal double? CaptureSlotOffset() =>
        _slotLayout is { } layout && (_scrollState.TargetOffset ?? _scroller?.HorizontalOffset ?? _unloadedSlotOffset) is { } offset
            ? layout.SnapOffset(_list.Items.Count, offset)
            : null;

    /// <summary>Reapply the saved slot after layout, adjusting only if the remembered card moved or the row shortened.</summary>
    internal bool TryRestoreSlotOffset(ScrollViewer scroller, RailSlotLayout layout, double savedOffset, object? remembered)
    {
        var count = _list.Items.Count;
        var index = remembered is null ? -1 : _list.Items.IndexOf(remembered);
        var offset = index >= 0 ? layout.ScrollOffset(index, count, savedOffset) : layout.SnapOffset(count, savedOffset);
        return TrySetSlotOffset(scroller, offset);
    }

    private bool TrySetSlotOffset(ScrollViewer scroller, double offset)
    {
        // An unmeasured extent would make ChangeView clamp at an intermediate offset. Try again after layout.
        if (offset > scroller.ScrollableWidth) return false;
        if (Math.Abs(scroller.HorizontalOffset - offset) < 0.5 && !_scrollState.IsAnimating) return true;
        if (!scroller.ChangeView(offset, null, null, disableAnimation: true)) return false;
        _scrollState.Reset();
        return true;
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
        if (sender is ScrollViewer scroller) _scrollState.ViewChanging(scroller.HorizontalOffset, e.FinalView.HorizontalOffset);
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        _scrollState.ViewChanged(e.IsIntermediate, Environment.TickCount64);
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
}
