using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private bool UsesHomeFocusMemory =>
#if DEBUG_SERVER
        IsHome && XamlFocusRouter.Enabled;
#else
        false;
#endif

#if DEBUG_SERVER
    private FocusMemory _homeFocusMemory = new();
    private int _homeFocusMove;
    private RowView? _homeFocusMoveRow;
    private DependencyObject? _homeFocusAllowedTarget;

    internal void GuardStoredHomeFocus(GettingFocusEventArgs args)
    {
        if (UsesHomeFocusMemory && _homeFocusMoveRow is not null
            && (_homeFocusAllowedTarget is null || !XamlFocusRouter.Within(args.NewFocusedElement, _homeFocusAllowedTarget)))
            args.TryCancel();
    }

    private MediaRow[] VisibleFocusRows() => _rows.Select(row => row.Row).ToArray();

    private (int Row, FocusMemoryPosition Card)? StoredHomeTarget()
    {
        if (_homeFocusMemory.ResolveZone(VisibleFocusRows()) is not { } index || _rows[index].SlotLayout is not { } slots)
            return null;
        var row = _rows[index].Row;
        // A new first row takes entry focus at its first card, even if a previous entry correction visited it.
        var card = !_homeFocusMemory.HasInput && _homeFocusMemory.FocusedZone != row.Id
            ? default : _homeFocusMemory.ResolveItem(row, slots);
        return (index, card);
    }

    internal void NoteHomeFocusInput()
    {
        if (!UsesHomeFocusMemory) return;
        _homeFocusMemory.NoteInput();
        CancelStoredHomeFocus();
    }

    internal void HomeFocusSwitchChanged()
    {
        CancelStoredHomeFocus();
        if (!CanFocusHome) return;
        for (var index = 0; index < _rows.Count; index++)
            if (TreeRailList(index) is { Tag: Rail rail } list)
            {
                if (!UsesHomeFocusMemory) rail.ClearMeasuredPanel();
                rail.ResetSlotPosition();
                if (UsesHomeFocusMemory) FinishRailSetup(list, _rows[index]);
            }

        if (UsesHomeFocusMemory && !_cardMenu.IsOpen && IsInRows(FocusManager.GetFocusedElement() as DependencyObject))
            RestoreStoredHomeFocus();
    }

    private void CancelStoredHomeFocus()
    {
        _homeFocusMove++;
        _homeFocusMoveRow = null;
    }

    private void RestoreStoredHomeFocus()
    {
        if (StoredHomeTarget() is { } target)
            MoveStoredHomeFocus(target.Row, target.Card, restoring: true);
    }

    private FocusMemoryPosition StoredRowItem(RowView row) =>
        row.SlotLayout is { } slots ? _homeFocusMemory.ResolveItem(row.Row, slots) : default;

    private void RouteStoredHomeFocus(int index, int item, Rail? rail, bool sameZone, XamlFocusRouter.Input input)
    {
        var row = _rows[index];
        var position = StoredRowItem(row);
        if (sameZone && input.Horizontal && rail is not null && row.SlotLayout is { } slots)
        {
            if (!rail.PrepareHorizontalStep(input.Key == FocusInput.Left ? -1 : 1, input.Repeat)) return;
            var offset = slots.ScrollOffset(item, FocusMemory.ItemCount(row.Row), position.Offset);
            position = new(item, item - (int)Math.Round(offset / slots.Pitch), offset);
        }
        MoveStoredHomeFocus(index, position, restoring: false);
    }

    private void MoveStoredHomeFocus(int index, FocusMemoryPosition position, bool restoring)
    {
        var row = _rows[index];
        if (row.SlotLayout is not { } slots) return;
        var move = ++_homeFocusMove;
        _homeFocusMoveRow = row;
        RealizeRow(index, "focus");
        if (position.Index >= row.Cards.Count)
        {
            _homeFocusMoveRow = null;
            return;
        }

        var card = row.Cards[position.Index];
        var rowId = DebugNavigationHistory.Identity(row.Row.Id);
        var itemId = card is CardView media ? DebugNavigationHistory.Identity(media.Card.ContentId) : "<explore-all>";
        var layouts = 0;
        var reason = "row-not-laid-out";
        bool Current() => move == _homeFocusMove && UsesHomeFocusMemory && CanFocusHome
            && index < _rows.Count && _rows[index] == row && row.Cards.IndexOf(card) == position.Index;

        FocusRetry.Until(Rows, () =>
        {
            if (!Current())
            {
                if (move == _homeFocusMove) _homeFocusMoveRow = null;
                return true;
            }
            try
            {
                if (TryFocus()) return true;
                layouts++;
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("Home focus memory", ex);
                GiveUp();
                return true;
            }
        }, stopped: GiveUp);

        bool TryFocus()
        {
            reason = "row-not-laid-out";
            if (RowPinOffset(index) is not { } top) return false;
            if (restoring)
            {
                RealizeVisibleRows(top);
                var offset = Math.Min(top, RowsScroller.ScrollableHeight);
                reason = "anchor-not-ready";
                if (Math.Abs(RowsScroller.VerticalOffset - offset) >= RailSlotLayout.OffsetTolerance)
                {
                    RowsScroller.ChangeView(null, offset, null, disableAnimation: true);
                    return false;
                }
            }
            reason = "offset-not-ready";
            if (TreeRailList(index) is not { Tag: Rail rail } list || !rail.PlaceStoredOffset(position.Offset, returning: restoring)) return false;
            reason = "card-not-realized";
            if (LiveCard(list, card) is not { } container) return false;
            reason = "focus-rejected";
            if (!FocusStoredCard(rail, card, container)) return false;

            _homeFocusMemory.Remember(VisibleFocusRows(), index, position.Index, position.Slot, slots);
            if (!ReferenceEquals(_lastCard?.Card, card)) CancelHomePrefetch();
            _lastCard = (index, card);
            QueueHomeArtwork();
            row.LastFocused = card;
            rail.Remembered = card;
            _homeFocusMoveRow = null;
            if (!restoring) PinRow(list);
            ShowStoredCard(list, card, container, restoring);
            if (DebugHomeReturnTiming.Shared.IsActive) DebugHomeReturnTiming.Shared.MarkFocused(DebugCardContainers());
            DebugNavigationHistory.Shared.Add("home", $"focus-memory {(restoring ? "restore" : "move")} page=Home row={rowId} item={itemId}"
                + $" index={position.Index} slot={position.Slot} offset={Rail.Epx(position.Offset)} layouts={layouts}");
            return true;
        }

        void GiveUp()
        {
            if (move != _homeFocusMove || _homeFocusMoveRow is null) return;
            try
            {
                if (!Current()) return;
                DebugNavigationHistory.Shared.Add("home", $"focus-memory gave-up row={rowId} item={itemId} reason={reason}");
                if (TreeRailList(index) is not { Tag: Rail rail } list) return;
                // A virtualizing panel can run out of layouts. Keep the fallback in the intended rail.
                foreach (var candidate in row.Cards.Select((tile, i) => (tile, distance: Math.Abs(i - position.Index)))
                    .OrderBy(candidate => candidate.distance))
                {
                    if (LiveCard(list, candidate.tile) is not { } container || !FocusStoredCard(rail, candidate.tile, container)) continue;
                    PinRow(list);
                    ShowStoredCard(list, candidate.tile, container, immediate: true);
                    return;
                }

                // An empty ItemsPanel can still accept focus on its list while its first cards lay out.
                _homeFocusAllowedTarget = list;
                list.Focus(FocusState.Keyboard);
            }
            catch (Exception ex) { Log.Error("Home focus memory fallback", ex); }
            finally
            {
                _homeFocusAllowedTarget = null;
                _homeFocusMoveRow = null;
            }
        }
    }

    private bool FocusStoredCard(Rail rail, BrowseTileView card, ContentControl container)
    {
        if (Rail.HasFocusWithin(container)) return true;
        _homeFocusAllowedTarget = container;
        try
        {
            return rail.FocusItem(card, FocusState.Keyboard, preserveHorizontalOffset: true) && Rail.HasFocusWithin(container);
        }
        finally { _homeFocusAllowedTarget = null; }
    }

    private void ShowStoredCard(ListView list, BrowseTileView card, ContentControl container, bool immediate)
    {
        ApplyTileFocus(container, list, focused: true);
        ShowCardFocusAfterLayout(list, card);
        if (card is not CardView media) return;
        _marqueeTimer.Stop();
        if (immediate) ShowMarquee(media);
        else
        {
            _pendingMarquee = media;
            _marqueeTimer.Start();
        }
    }
#endif
}
