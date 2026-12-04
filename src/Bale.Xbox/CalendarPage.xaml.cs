using System.Collections.ObjectModel;
using Bale.Core;
using Bale.Core.Browse;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace Bale.Xbox;

/// <summary>TvCalendarScreen: persistent week controls above day-snapped horizontal poster shelves.</summary>
public sealed partial class CalendarPage : Page, IRestoresFocus
{
    private readonly List<CalendarFilterView> _filters =
        [new(CalendarFilter.Following), new(CalendarFilter.Trending), new(CalendarFilter.All)];
    private readonly ObservableCollection<CalendarDayView> _days = new();
    private readonly Rail _filterRail;
    private readonly Rail _dateRail;
    private readonly Rail _actionRail;
    private readonly CardMenuHost _cardMenu;
    // RT-1/RT-6: the page's own focus-memory store (Rust), written as focus moves in a day row; zones are days (RT-2).
    private readonly FocusMemory _memory = new();
    private CalendarFilter _filter = CalendarFilters.FromPreference(AppSettings.CalendarFilter);
    private DateOnly _today = DateOnly.FromDateTime(DateTime.Now);
    private DateOnly _weekStart;
    private DateOnly _selectedDay;
    private CalendarWeek _week;
    private CalendarFeed? _feed;
    private SiloClient? _client;
    private string? _profileId;
    private CancellationTokenSource? _loadCancellation;
    private int _loadVersion;
    private int _focusVersion;
    private int _tintVersion;
    private bool _active;
    private bool _loading;
    private bool _needsLoad = true;
    private bool _entryPending = true;
    private bool _returning;
    private bool _updating;
    // A root-tab re-selection resets to the filter. Only a click creates a detail-return target.
    private CalendarReturnTarget? _returnTarget;
    private AmbientTint.WashAnimation? _wash;
    private Color? _tint;

    public CalendarPage()
    {
        InitializeComponent();
        _cardMenu = new CardMenuHost(this, CalendarScroller, OpenCard);
        _cardMenu.Changed += OnCardChanged;
        _week = CalendarWeek.Empty(_today);
        _weekStart = _week.Start;
        _selectedDay = _today;
        for (var i = 0; i < 7; i++)
        {
            _days.Add(new CalendarDayView());
        }

        Filters.ItemsSource = _filters;
        WeekDates.ItemsSource = DayShelves.ItemsSource = _days;
        // Deliberately follow Apple TV's CalendarFilterBar / CalendarWeekStrip defaultFocus
        // (silo-apple PR #527), not Android TV's geometric entry or last-focused controls.
        _filterRail = Rail.Attach(Filters);
        _filterRail.Pin = false;
        _filterRail.EntryItem = () => _filters.First(view => view.Filter == _filter);
        _dateRail = Rail.Attach(WeekDates);
        _dateRail.Pin = false;
        _dateRail.EntryItem = () => _days.FirstOrDefault(day => day.Date == _selectedDay);
        _actionRail = Rail.Attach(StateActions);
        _actionRail.Pin = false;
        PreviewKeyDown += OnPreviewKeyDown;
        GettingFocus += OnGettingFocus;
        // The calendar's day snap is the only vertical scrolling authority, including for controls.
        CalendarScroller.BringIntoViewRequested += (_, args) => args.Handled = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        Render(_week, "LoadingState");
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Log.Info("Calendar: navigated to");
        await LoadAsync();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _active = true;
        ShowTint(_tint);

        if (_returnTarget is not null && !_needsLoad && !_loading)
        {
            RestoreReturnTarget();
        }
        else if (_entryPending && !_loading)
        {
            FocusContent();
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _active = false;
        _needsLoad |= _loading;
        _loadVersion++;
        _focusVersion++;
        _tintVersion++;
        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        _loadCancellation = null;
        _loading = false;
        _wash?.Dispose();
        _wash = null;
    }

    private async Task LoadAsync(bool refresh = false)
    {
        if (Session.Client is not { } client)
        {
            ShowMessage("Error", "Sign in to load calendar.");
            _entryPending = true;
            return;
        }

        // A CalendarFeed cache belongs to this screen AND profile, never to another viewer.
        if (!ReferenceEquals(_client, client) || _profileId != client.ProfileId)
        {
            _client = client;
            _profileId = client.ProfileId;
            _feed = new CalendarFeed(client.Api, client.Browse);
        }

        _loadCancellation?.Cancel();
        _loadCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;
        var version = ++_loadVersion;
        var profile = client.ProfileId;
        var feed = _feed!;
        _today = DateOnly.FromDateTime(DateTime.Now);
        var timezone = TimeZoneInfo.Local;
        var cached = refresh && _week.Start == _weekStart && !_needsLoad ? _week : feed.CachedWeek(_weekStart, _filter, timezone);
        _needsLoad = true;
        _loading = true;
        Render(cached ?? CalendarWeek.Empty(_weekStart), cached is null ? "LoadingState" : cached.HasItems ? "ContentState" : "Empty");
        try
        {
            var week = await feed.LoadWeekAsync(_weekStart, _filter, timezone, cancellation.Token);
            if (!IsCurrentLoad())
            {
                return;
            }

            _needsLoad = false;
            Render(week, week.HasItems ? "ContentState" : "Empty");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A newer filter/week or leaving the page owns the result now.
        }
        catch (Exception ex)
        {
            if (IsCurrentLoad())
            {
                Log.Error("Calendar load", ex);
                // CalendarViewModel keeps usable cached shelves when revalidation fails.
                if (cached?.HasItems != true)
                {
                    ShowMessage("Error", CalendarFeed.ErrorMessage(ex));
                }
            }
        }
        finally
        {
            if (version == _loadVersion)
            {
                _loading = false;
                if (_active)
                {
                    if (_returnTarget is not null)
                    {
                        RestoreReturnTarget();
                    }
                    else if (_entryPending)
                    {
                        FocusContent();
                    }
                }
            }
        }

        bool IsCurrentLoad() => version == _loadVersion && !cancellation.IsCancellationRequested
            && ReferenceEquals(client, Session.Client) && client.ProfileId == profile;
    }

    private void Render(CalendarWeek week, string state)
    {
        _updating = true;
        try
        {
            _week = week;
            for (var i = 0; i < _days.Count; i++)
            {
                _days[i].Update(week.Days[i], _today, _selectedDay);
            }

            foreach (var filter in _filters)
            {
                filter.Selected = filter.Filter == _filter;
            }

            MonthYear.Text = week.MonthYear();
            TodayButton.Visibility = week.IsCurrentWeek(_today) ? Visibility.Collapsed : Visibility.Visible;
            if (state == "Empty")
            {
                ShowMessage(state);
            }
            else
            {
                VisualStateManager.GoToState(this, state, false);
            }
        }
        finally
        {
            _updating = false;
        }

        _ = UpdateTintAsync(week.Days.SelectMany(day => day.Items).FirstOrDefault(item => item.PosterUrl is not null)?.PosterUrl);
    }

    private void ShowMessage(string state, string? error = null)
    {
        MessageTitle.Text = error ?? CalendarFilters.EmptyTitle(_filter);
        MessageCopy.Text = state == "Error" ? "Press the week arrows to try another week." : CalendarFilters.EmptyCopy(_filter);
        _actionRail.Remembered = null;
        StateActions.ItemsSource = state == "Error"
            ? new List<CalendarActionView> { new("Refresh") }
            : CalendarFilters.EmptyLinks(_filter).Select(filter => new CalendarActionView(filter.ToString(), filter)).ToList();
        VisualStateManager.GoToState(this, state, false);
    }

    private async void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: CalendarFilterView view })
        {
            return;
        }

        var changed = _filter != view.Filter;
        _filter = view.Filter;
        foreach (var filter in _filters)
        {
            filter.Selected = filter.Filter == _filter;
        }

        if (changed)
        {
            AppSettings.CalendarFilter = CalendarFilters.Preference(_filter);
            await LoadAsync();
        }
    }

    private async void OnActionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CalendarActionView action })
        {
            if (action.Filter is { } filter)
            {
                _filter = filter;
                AppSettings.CalendarFilter = CalendarFilters.Preference(filter);
            }

            // The pressed action leaves with the message: keep focus in the persistent controls.
            FocusContent();
            await LoadAsync(refresh: action.Filter is null);
        }
    }

    private async void OnPreviousWeekClick(object sender, RoutedEventArgs e) => await MoveWeekAsync(-7);
    private async void OnNextWeekClick(object sender, RoutedEventArgs e) => await MoveWeekAsync(7);

    private async Task MoveWeekAsync(int days)
    {
        _weekStart = _weekStart.AddDays(days);
        _today = DateOnly.FromDateTime(DateTime.Now);
        _selectedDay = CalendarWeek.Empty(_weekStart).InitialSelectedDay(_today);
        await LoadAsync();
    }

    private async void OnTodayClick(object sender, RoutedEventArgs e)
    {
        _today = DateOnly.FromDateTime(DateTime.Now);
        _weekStart = CalendarWeek.StartOfWeek(_today);
        _selectedDay = _today;
        // Today disappears on arrival; the highlighted date, not the shell, receives its focus.
        var load = LoadAsync();
        FocusSelectedDay();
        await load;
    }

    private void OnDayClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CalendarDayView day })
        {
            _selectedDay = day.Date;
            foreach (var date in _days)
            {
                date.Select(_selectedDay);
            }

            // PM-Cal-3: the day's first card, else the next day with events; none: focus stays on the day.
            if (_week.HasItems && DayShelves.Visibility == Visibility.Visible
                && CalendarFocus.SelectDay(_week, _days.IndexOf(day)) is { } target)
            {
                FocusDay(_days[target.DayIndex], target.Entry);
            }
        }
    }

    private void OnDayFocus(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CalendarDayView day })
        {
            day.SetFocused(true);
        }
    }

    private void OnDayBlur(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CalendarDayView day })
        {
            day.SetFocused(false);
        }
    }

    private void OnControlsFocus(object sender, RoutedEventArgs e) => ScrollToControls();

    /// <summary>Apple TV CalendarFilterBar (PR #527): enter at the active filter, not a geometric descendant.</summary>
    internal void FocusContent()
    {
        Log.Info("Calendar: focus content (selected pill)");
        _entryPending = false;
        _returning = false;
        var version = ++_focusVersion;
        ScrollToControls();
        FocusRetry.Until(Filters, () => !_active || version != _focusVersion || _filterRail.Focus());
    }

    private void FocusSelectedDay()
    {
        var version = ++_focusVersion;
        ScrollToControls();
        FocusRetry.Until(WeekDates, () => !_active || version != _focusVersion || _dateRail.Focus());
    }

    private void FocusDay(CalendarDayView day, CalendarFocusEntry entry, bool bottomAlign = false)
    {
        var version = ++_focusVersion;
        FocusRetry.Until(DayShelves, () =>
        {
            if (!_active || version != _focusVersion)
            {
                return true;
            }

            PinShelf(day, bottomAlign);
            if (ShelfView(day) is not { Count: > 0 } rail)
            {
                return false;
            }

            // PM-Cal-1: a day row enters on its remembered card, PM-Cal-3 / the strip on its first. FocusItem keeps the row
            // where it stands when the card is in view, so returning vertically never re-pins it sideways.
            var target = entry == CalendarFocusEntry.First || day.LastFocused is null || rail.IndexOf(day.LastFocused) < 0
                ? rail.CardAt(0)
                : day.LastFocused;
            return rail.FocusItem(target, FocusState.Keyboard);
        });
    }

    /// <summary>Every vertical move is explicit. Edges consume Up/Down even when focus cannot move.</summary>
    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Handled || _cardMenu.IsOpen) return;
        try
        {
            var step = e.Key switch
            {
                VirtualKey.Up or VirtualKey.GamepadDPadUp or VirtualKey.GamepadLeftThumbstickUp => -1,
                VirtualKey.Down or VirtualKey.GamepadDPadDown or VirtualKey.GamepadLeftThumbstickDown => 1,
                _ => 0,
            };
            var source = e.OriginalSource as DependencyObject;
            if (step == 0)
            {
                MoveBesideDates(source, e);
                return;
            }

            // Never leave an unhandled vertical edge for geometric focus to turn into a sideways move.
            e.Handled = true;
            CalendarFocusRegion region;
            var dayIndex = -1;
            if (IsWithin(source, Filters))
            {
                region = CalendarFocusRegion.Filters;
            }
            else if (IsWithin(source, WeekStrip))
            {
                region = CalendarFocusRegion.WeekStrip;
            }
            else if (FocusedDay(source) is { } day)
            {
                region = CalendarFocusRegion.DayRow;
                dayIndex = _days.IndexOf(day);
            }
            else if (IsWithin(source, StateActions))
            {
                region = CalendarFocusRegion.StateActions;
            }
            else
            {
                return;
            }

            if (CalendarFocus.Move(_week, region, step, dayIndex) is not { } target)
            {
                return;
            }

            // Keep the existing held-Up handoff: release before leaving shelves or controls.
            if (step < 0 && e.KeyStatus.WasKeyDown
                && (IsWithin(source, Controls) || region == CalendarFocusRegion.DayRow && target.Region == CalendarFocusRegion.WeekStrip))
            {
                return;
            }

            switch (target.Region)
            {
                case CalendarFocusRegion.TopBar:
                    _focusVersion++;
                    ShellPage.Current?.FocusSelectedTab();
                    break;
                case CalendarFocusRegion.Filters:
                    FocusContent();
                    break;
                case CalendarFocusRegion.WeekStrip:
                    FocusSelectedDay();
                    break;
                case CalendarFocusRegion.DayRow when DayShelves.Visibility == Visibility.Visible:
                    FocusDay(_days[target.DayIndex], target.Entry, bottomAlign: region == CalendarFocusRegion.DayRow);
                    break;
                case CalendarFocusRegion.StateActions when StatePanel.Visibility == Visibility.Visible && !_loading:
                    _focusVersion++;
                    _actionRail.Remembered = null;
                    _actionRail.Focus(FocusState.Keyboard);
                    break;
            }
        }
        catch (Exception ex)
        {
            e.Handled = true;
            Log.Error("Calendar navigation", ex);
        }
    }

    /// <summary>
    /// Left/Right along the week strip (PM-Cal-2), decided by <see cref="CalendarFocus.MoveInWeekStrip"/> here on the page's
    /// tunnelling pass, before the dates' Rail or the focus engine sees the key: the first day's Left reaches the
    /// previous-week arrow and the last day's Right the next-week arrow.
    /// </summary>
    private void MoveBesideDates(DependencyObject? source, KeyRoutedEventArgs e)
    {
        var step = e.Key switch
        {
            VirtualKey.Left or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadLeftThumbstickLeft => -1,
            VirtualKey.Right or VirtualKey.GamepadDPadRight or VirtualKey.GamepadLeftThumbstickRight => 1,
            _ => 0,
        };
        if (step == 0 || !IsWithin(source, WeekStrip))
        {
            return;
        }

        var day = IsWithin(source, WeekDates) ? _days.FirstOrDefault(view => ItemContainer(WeekDates, view) is { } container && IsWithin(source, container)) : null;
        CalendarStripStop? from = day is not null ? CalendarStripStop.Day
            : IsWithin(source, PreviousWeekButton) ? CalendarStripStop.PreviousWeek
            : IsWithin(source, NextWeekButton) ? CalendarStripStop.NextWeek
            : IsWithin(source, TodayButton) ? CalendarStripStop.Today
            : null;
        if (from is not { } stop)
        {
            return;
        }

        // FR-3: an end of the strip consumes the key; focus stays.
        e.Handled = true;
        var dayIndex = day is null ? -1 : _days.IndexOf(day);
        switch (CalendarFocus.MoveInWeekStrip(stop, dayIndex, step, _days.Count, TodayButton.Visibility == Visibility.Visible))
        {
            case { Stop: CalendarStripStop.PreviousWeek }:
                PreviousWeekButton.Focus(FocusState.Keyboard);
                break;
            case { Stop: CalendarStripStop.NextWeek }:
                NextWeekButton.Focus(FocusState.Keyboard);
                break;
            case { Stop: CalendarStripStop.Today }:
                TodayButton.Focus(FocusState.Keyboard);
                break;
            case { Stop: CalendarStripStop.Day, DayIndex: var index }:
                ItemControl(WeekDates, _days[index])?.Focus(FocusState.Keyboard);
                break;
        }
    }

    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (_cardMenu.IsOpen) return;
        try
        {
            if (!_returning && !IsWithin(args.OldFocusedElement, this) && IsWithin(args.NewFocusedElement, this)
                && ItemControl(Filters, _filters.First(view => view.Filter == _filter)) is { } filter)
            {
                args.TrySetNewFocusedElement(filter);
            }
        }
        catch (Exception ex)
        {
            Log.Error("Calendar entry focus", ex);
        }
    }

    /// <summary>Day rows draw from the Rust rail model on the 6-slot Calendar layout, decided before the rail's first layout.</summary>
    private void OnRailLoading(FrameworkElement sender, object args)
    {
        if (sender is MediaRail shelf) shelf.UseModelView(RailSlotLayout.Calendar);
    }

    private void OnRailLoaded(object sender, RoutedEventArgs e)
    {
        // DayShelves holds the same seven day views for the page's life, so a shelf's day never changes.
        if (sender is not MediaRail { IsAttached: false, DataContext: CalendarDayView day } shelf || shelf.AttachModel() is not { } rail)
        {
            return;
        }

        // The page chooses every entry (PM-Cal-1/3); the view must not redirect it to its remembered card.
        rail.SuppressEntryRedirect = () => true;
        rail.Remembered = day.LastFocused;
        rail.ItemInvoked += OpenCard;
        rail.ItemFocused += (_, item) =>
        {
            if (!_updating && !_returning && item is CalendarCardView card)
            {
                day.LastFocused = card;
                RememberCard(day, rail, card);
                SelectDayOf(day);
            }
        };
#if DEBUG_SERVER
        rail.DebugName = CalendarFocus.DayZone(day.Date);
        rail.OffsetChanged += () => rail.DebugNote("shown", "");
#endif
    }

    /// <summary>
    /// PM-Cal-3: the selected day follows the focused card. Only the strip's selection state changes (no focus, no scroll),
    /// so the strip's entry (the selected day) is this card's day when Up leaves the rows.
    /// </summary>
    private void SelectDayOf(CalendarDayView day)
    {
        if (CalendarFocus.SelectedDayForCard(_week, _days.IndexOf(day), _selectedDay) is not { } date) return;
        _selectedDay = date;
        foreach (var view in _days)
        {
            view.Select(_selectedDay);
        }
    }

    /// <summary>RT-1: written as focus moves: the day's zone, the card's id, index and slot (hints for a card that is gone).</summary>
    private void RememberCard(CalendarDayView day, RailView rail, CalendarCardView card)
    {
        var index = rail.IndexOf(card);
        if (index < 0) return;
        _memory.RememberRail(CalendarFocus.DayZone(day.Date), card.Item.ContentId, index,
            RailRealization.SlotOf(index, rail.Offset, rail.Layout.Pitch), rail.Layout, focused: true);
    }

#if DEBUG_SERVER
    internal string DescribeFocusMemory()
    {
        var source = FocusManager.GetFocusedElement() as DependencyObject;
        var zone = FocusedDay(source) is { } day ? CalendarFocus.DayZone(day.Date) : null;
        return XamlFocusRouter.DescribeMemory("Calendar", _memory, zone);
    }
#endif

    private void OnCardFocus(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ContentControl { Content: CalendarCardView view } item)
        {
            CardFocus.Apply(item, focused: true);
            _ = UpdateTintAsync(view.Item.PosterUrl);
        }
    }

    private void OnCardBlur(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is ContentControl { Content: CalendarCardView } item)
        {
            CardFocus.Apply(item, focused: false);
        }
    }

    private void OpenCard(object item)
    {
        if (item is CalendarCardView view && _days.FirstOrDefault(candidate => candidate.Cards.Contains(view)) is { } day
            && ShellPage.Current is { } shell)
        {
            _returnTarget = new CalendarReturnTarget(day.Date, view.Item.ContentId, _days.IndexOf(day), day.Cards.IndexOf(view));
            day.LastFocused = view;
            _returning = true;
            _focusVersion++;
            if (view.Item.SeriesEntry is { } series)
            {
                shell.OpenDetail(series);
            }
            else
            {
                shell.OpenDetail(view.Item.ContentId);
            }
        }
    }

    private void OnCardChanged(object item)
    {
        if (item is not CalendarCardView view) return;
        foreach (var card in _days.SelectMany(day => day.Cards).Where(card => card.Item.ContentId == view.Item.ContentId))
        {
            card.Update(card.Item with { Watched = view.Item.Watched });
        }

        _week = _week with
        {
            Days = _week.Days.Select(day => day with
            {
                Items = day.Items.Select(card => card.ContentId == view.Item.ContentId ? card with { Watched = view.Item.Watched } : card).ToList(),
            }).ToList(),
        };
    }

    /// <summary>Back belongs to the shell's normal content → tab → Home chain.</summary>
    public void RestoreFocus()
    {
        Log.Info($"Calendar: restore focus (target={_returnTarget is not null}, needsLoad={_needsLoad}, active={_active})");
        // OnLoaded may already have put focus back on the opened card and cleared the target;
        // falling through to FocusContent would then move it up to the selected pill.
        if (_returnTarget is null && !_needsLoad && IsWithin(FocusManager.GetFocusedElement() as DependencyObject, DayShelves))
        {
            return;
        }

        _entryPending = false;
        _returning = _returnTarget is not null;
        if (_needsLoad)
        {
            _ = LoadAsync(refresh: true);
        }
        else
        {
            RestoreReturnTarget();
        }
    }

    private void RestoreReturnTarget()
    {
        if (_returnTarget is not { } target || DayShelves.Visibility != Visibility.Visible || _week.Locate(target) is not { } location)
        {
            Log.Info($"Calendar: return target unresolved (target={_returnTarget is not null}, shelves={DayShelves.Visibility})");
            _returnTarget = null;
            FocusContent();
            return;
        }

        // Core resolves the event identity, following corrected air dates across day shelves.
        var day = _days[location.DayIndex];
        var card = day.Cards[location.ItemIndex];
        var version = ++_focusVersion;
        var attempts = 0;
        FocusRetry.Until(DayShelves, () =>
        {
            if (!_active || version != _focusVersion)
            {
                return true;
            }

            PinShelf(day);
            if (ShelfView(day) is { Count: > 0 } rail)
            {
                // RT-3: the card by id (Core already followed it across days), in its remembered slot where the row allows,
                // placed before focus so the return does not animate (RT-7).
                var ids = rail.Cards.Select(item => (item as CalendarCardView)?.Item.ContentId ?? string.Empty).ToArray();
                if (_memory.ResolveRail(CalendarFocus.DayZone(day.Date), ids, rail.Layout) is { } position
                    && position.Index == location.ItemIndex)
                {
                    rail.PlaceAt(position);
                }

                rail.Remembered = card;
                if (rail.FocusItem(card, FocusState.Programmatic) && rail.ContainerFor(card) is { FocusState: not FocusState.Unfocused })
                {
                    Log.Info("Calendar: return target restored");
                    day.LastFocused = card;
                    _returnTarget = null;
                    _returning = false;
                    return true;
                }
            }

            if (++attempts >= 50)
            {
                Log.Info($"Calendar: return target focus gave up (rail={ShelfView(day) is not null})");
                _returnTarget = null;
                FocusContent();
                return true;
            }

            return false;
        });
    }

    private void PinShelf(CalendarDayView day, bool bottomAlign = false)
    {
        if (ItemContainer(DayShelves, day) is FrameworkElement shelf)
        {
            var top = shelf.TransformToVisual(CalendarContent).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
            // CalendarView.swift:398-417 aligns the bottom only when moving between shelves.
            var offset = bottomAlign ? top + shelf.ActualHeight - CalendarScroller.ViewportHeight : top;
            CalendarScroller.ChangeView(null, Math.Max(0, offset), null);
        }
    }

    private void ScrollToControls() => CalendarScroller.ChangeView(null, 0, null);

    private RailView? ShelfView(CalendarDayView day) =>
        ItemContainer(DayShelves, day) is { } container ? Rail.FindChild<MediaRail>(container)?.ModelView : null;

    private CalendarDayView? FocusedDay(DependencyObject? source) =>
        _days.FirstOrDefault(day => ShelfView(day) is { } rail && IsWithin(source, rail));

    private static DependencyObject? ItemContainer(ItemsControl list, object item) =>
        list.ItemsPanelRoot?.Children.FirstOrDefault(container => container switch
        {
            ContentControl control => ReferenceEquals(control.Content, item),
            ContentPresenter presenter => ReferenceEquals(presenter.Content, item),
            FrameworkElement element => ReferenceEquals(element.DataContext, item),
            _ => false,
        });

    private static Control? ItemControl(ItemsControl list, object item) => ItemContainer(list, item) switch
    {
        Control { IsTabStop: true } control => control,
        { } container => FocusManager.FindFirstFocusableElement(container) as Control,
        _ => null,
    };

    private static bool IsWithin(DependencyObject? element, DependencyObject ancestor)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private Task UpdateTintAsync(Uri? poster)
    {
        var version = ++_tintVersion;
        AmbientTint.Apply(Wash, poster, tint =>
        {
            if (version != _tintVersion)
            {
                return;
            }

            _tint = tint;
            if (!_active)
            {
                return;
            }

            ShowTint(tint);
        });
        return Task.CompletedTask;
    }

    private void ShowTint(Color? tint)
    {
        try
        {
            _wash ??= new AmbientTint.WashAnimation(Wash, Wash.Fill as LinearGradientBrush);
            _wash.Show(tint);
        }
        catch (Exception ex)
        {
            Log.Error("Calendar backdrop", ex);
        }
    }
}
