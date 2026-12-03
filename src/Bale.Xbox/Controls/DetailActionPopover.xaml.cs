#if DEBUG_SERVER
using Bale.Core.Browse;
#endif
using Bale.Core.Detail;
using Bale.Xbox.Services;
using Windows.Foundation;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Controls;

public enum DetailMoreAction
{
    ShowSeriesInfo,
    ToggleFavorite,
    ToggleWatched,
    ToggleSeasonWatched,
    GoToSeason,
    GoToSeries,
    Quality,
    Audio,
    Subtitles,
    Edition,
}

public sealed record DetailMoreState(
    bool ShowSeriesInfo,
    bool IsFavorite,
    string WatchedLabel,
    bool IsWatched,
    bool ShowSeasonWatched,
    string SeasonWatchedLabel,
    bool IsSeasonWatched,
    bool ShowGoToSeason,
    string GoToSeasonLabel,
    bool ShowGoToSeries);

/// <summary>
/// Side-anchored More actions popover for DetailPage, matching tvOS TVActionPopoverMenu
/// (TVActionPopoverMenu.swift:35-503): 280 epx wide beside the More button, no dark scrim,
/// focus entry on first action, Up/Down stop at ends, Back-on-release or outside tap dismisses.
/// </summary>
public sealed partial class DetailActionPopover : UserControl
{
    private Button? _anchor;
    private UIElement? _focusRoot;
    private bool _backPressed;

    public DetailActionPopover()
    {
        InitializeComponent();
        V2Menu.Dismissed += () => Dismiss();
        SizeChanged += (_, _) => PositionMenu();
        Unloaded += (_, _) => Hide();
    }

    public bool IsOpen => V2Menu.IsOpen || ModalLayer.Visibility == Visibility.Visible;
    public event Action<DetailMoreAction>? ActionSelected;
    public event Action? Dismissed;

    public void Show(DetailMoreState state, Button anchor)
    {
        Hide();
        _anchor = anchor;
        ShowSeriesInfoItem.Visibility = state.ShowSeriesInfo ? Visibility.Visible : Visibility.Collapsed;
        FavoriteLabel.Text = state.IsFavorite ? "Remove from Favorites" : "Add to Favorites";
        FavoriteOutline.Visibility = state.IsFavorite ? Visibility.Collapsed : Visibility.Visible;
        FavoriteBroken.Visibility = state.IsFavorite ? Visibility.Visible : Visibility.Collapsed;
        WatchedLabel.Text = state.WatchedLabel;
        WatchedMarkIcon.Visibility = state.IsWatched ? Visibility.Collapsed : Visibility.Visible;
        WatchedUnmarkIcon.Visibility = state.IsWatched ? Visibility.Visible : Visibility.Collapsed;
        SeasonWatchedItem.Visibility = state.ShowSeasonWatched ? Visibility.Visible : Visibility.Collapsed;
        SeasonWatchedLabel.Text = state.SeasonWatchedLabel;
        SeasonMarkIcon.Visibility = state.IsSeasonWatched ? Visibility.Collapsed : Visibility.Visible;
        SeasonUnmarkIcon.Visibility = state.IsSeasonWatched ? Visibility.Visible : Visibility.Collapsed;
        SeasonItem.Visibility = state.ShowGoToSeason ? Visibility.Visible : Visibility.Collapsed;
        GoToSeasonLabel.Text = state.GoToSeasonLabel;
        SeriesItem.Visibility = state.ShowGoToSeries ? Visibility.Visible : Visibility.Collapsed;

        _backPressed = false;
        _focusRoot = Window.Current.Content;
        if (_focusRoot is not null) _focusRoot.GettingFocus += OnRootGettingFocus;
        ModalLayer.Visibility = Visibility.Visible;
        IsHitTestVisible = true;
        Scroller.ChangeView(null, 0, null, disableAnimation: true);

        var first = FirstVisibleRow();
        FocusRetry.Until(this, () => !IsOpen || (PositionMenu() && first is not null && first.Focus(FocusState.Programmatic) && first.FocusState != FocusState.Unfocused));
    }

    public void Hide()
    {
        ModalLayer.Visibility = Visibility.Collapsed;
        V2Menu.Hide();
        IsHitTestVisible = false;
        _backPressed = false;
        _anchor = null;
        if (_focusRoot is not null) _focusRoot.GettingFocus -= OnRootGettingFocus;
        _focusRoot = null;
    }

    public bool Dismiss()
    {
        if (!IsOpen) return false;
        Hide();
        Dismissed?.Invoke();
        return true;
    }

    private Button[] VisibleRows() =>
        [.. Options.Children.OfType<Button>().Where(row => row.Visibility == Visibility.Visible && row.IsEnabled)];

#if DEBUG_SERVER
    internal XamlFocusRouter.Binding RouterZone() => V2Menu.IsOpen ? V2Menu.RouterZone("more")
        : XamlFocusRouter.Controls("more", VisibleRows(), layout: FocusZoneLayout.Vertical);
#endif

    private Button? FirstVisibleRow() => VisibleRows().FirstOrDefault();

    private bool PositionMenu()
    {
        if (!IsOpen || _anchor is null || ActualWidth <= 0 || ActualHeight <= 0) return false;
        try
        {
            MenuPanel.UpdateLayout();
            var anchor = _anchor.TransformToVisual(this).TransformBounds(new Rect(0, 0, _anchor.ActualWidth, _anchor.ActualHeight));
            var panelWidth = MenuPanel.ActualWidth > 0 ? MenuPanel.ActualWidth : ActionPopoverPlacement.PanelWidth;
            var placement = ActionPopoverPlacement.Compute(
                anchorLeft: anchor.Left,
                anchorTop: anchor.Top,
                anchorRight: anchor.Right,
                panelWidth: panelWidth,
                panelHeight: MenuPanel.ActualHeight,
                canvasWidth: ActualWidth,
                canvasHeight: ActualHeight);
            Scroller.MaxHeight = Math.Max(0, placement.MaxHeight - 14);
            MenuPanel.Margin = new Thickness(placement.X, placement.Y, 0, 0);
            return MenuPanel.ActualWidth > 0 && MenuPanel.ActualHeight > 0;
        }
        catch (Exception ex)
        {
            Log.Error("Detail action popover placement", ex);
            return false;
        }
    }

    private void OnPanelSizeChanged(object sender, SizeChangedEventArgs e) => PositionMenu();

    private void OnRootGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        try
        {
            if (!IsOpen || IsWithin(args.NewFocusedElement)) return;
            if (FirstVisibleRow() is not { } fallback || !args.TrySetNewFocusedElement(fallback)) args.Cancel = true;
        }
        catch (Exception ex)
        {
            Log.Error("Detail action popover focus", ex);
        }
    }

    private bool IsWithin(DependencyObject? element)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, this)) return true;
        }
        return false;
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            if (e.Key is VirtualKey.Escape or VirtualKey.Back or VirtualKey.GamepadB)
            {
                _backPressed = true;
                e.Handled = true;
                return;
            }

            var step = SettingsInput.VerticalStep(e.Key);
            if (step != 0)
            {
                var rows = VisibleRows();
                if (rows.Length > 0)
                {
                    var index = Array.FindIndex(rows, row => row.FocusState != FocusState.Unfocused);
                    var next = index < 0 ? 0 : Math.Clamp(index + step, 0, rows.Length - 1);
                    rows[next].Focus(FocusState.Keyboard);
                }
                e.Handled = true;
            }
            else if (e.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.Tab
                or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadDPadRight
                or VirtualKey.GamepadLeftThumbstickLeft or VirtualKey.GamepadLeftThumbstickRight)
            {
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            Log.Error("Detail action popover keys", ex);
        }
    }

    private void OnPreviewKeyUp(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Escape or VirtualKey.Back or VirtualKey.GamepadB)) return;
        e.Handled = true;
        if (_backPressed) Dismiss();
    }

    private void OnBackgroundTapped(object sender, TappedRoutedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, ModalLayer)) return;
        e.Handled = true;
        Dismiss();
    }

    private void OnRowFocus(object sender, RoutedEventArgs e) => RecolorIcons(sender as DependencyObject, focused: true);
    private void OnRowBlur(object sender, RoutedEventArgs e) => RecolorIcons(sender as DependencyObject, focused: false);

    private static void RecolorIcons(DependencyObject? node, bool focused)
    {
        if (node is null) return;
        if (node is Windows.UI.Xaml.Shapes.Shape { Stroke: not null } shape)
        {
            shape.Stroke = new SolidColorBrush(focused ? Color.FromArgb(255, 11, 11, 12) : Color.FromArgb(230, 255, 255, 255));
        }
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            RecolorIcons(VisualTreeHelper.GetChild(node, i), focused);
        }
    }

    private void Select(DetailMoreAction action)
    {
        if (!IsOpen) return;
        Hide();
        ActionSelected?.Invoke(action);
    }

    internal void ShowV2(DetailMoreState state, Button anchor,
        IReadOnlyList<(DetailMoreAction Action, string Label, string? Value)> playbackActions, DetailMoreAction? preferred)
    {
        Hide();
        var actions = new List<(DetailMoreAction Action, OverlayMenuRow Row)>();
        foreach (var (action, label, value) in playbackActions) Add(action, label, value, drillIn: true);
        if (state.ShowSeriesInfo) Add(DetailMoreAction.ShowSeriesInfo, "Show Series Info");
        Add(DetailMoreAction.ToggleFavorite, state.IsFavorite ? "Remove from Favorites" : "Add to Favorites");
        Add(DetailMoreAction.ToggleWatched, state.WatchedLabel);
        if (state.ShowSeasonWatched) Add(DetailMoreAction.ToggleSeasonWatched, state.SeasonWatchedLabel);
        if (state.ShowGoToSeason) Add(DetailMoreAction.GoToSeason, state.GoToSeasonLabel);
        if (state.ShowGoToSeries) Add(DetailMoreAction.GoToSeries, "Go to Series");

        IsHitTestVisible = true;
        V2Menu.Show("More", actions.Select(entry => entry.Row).ToArray(),
            () => anchor.TransformToVisual(V2Menu).TransformBounds(new Rect(0, 0, anchor.ActualWidth, anchor.ActualHeight)),
            initialRow: actions.FindIndex(entry => entry.Action == preferred), dividerBefore: playbackActions.Count);

        void Add(DetailMoreAction action, string label, string? value = null, bool drillIn = false) =>
            actions.Add((action, new OverlayMenuRow(label, () => Select(action), value, DrillIn: drillIn)));
    }

    private void OnShowSeriesInfoClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.ShowSeriesInfo);
    private void OnFavoriteClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.ToggleFavorite);
    private void OnWatchedClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.ToggleWatched);
    private void OnSeasonWatchedClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.ToggleSeasonWatched);
    private void OnGoToSeasonClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.GoToSeason);
    private void OnSeriesClick(object sender, RoutedEventArgs e) => Select(DetailMoreAction.GoToSeries);
}
