//! One rail's model for a view that measures nothing (ui-spec §6.7 rule 10): positions, the exact extent, the
//! whole-slot offset, focus moves with edge stops, and which indexes the view shows, fades and loads. The view
//! places a fixed pool of card views at [`RailModel::x`] − offset and animates to [`RailModel::offset`].
//!
//! The scroll rules are the current Xbox rail's (`Rail.cs`, `RailSlotLayout.ScrollOffset`), unchanged:
//! - a Left/Right step from the first/last item is an edge stop: nothing moves (§6.2 rule 2);
//! - a step walks across the visible slots without scrolling; leaving the first or last slot scrolls one pitch;
//!   index 0 always goes back to offset 0; a row of at most `visible_slots` items never scrolls;
//! - steps start from the offset the rail chose (the model's), never from a reported one;
//! - entering a row at a remembered card puts it in its remembered slot where the row allows (§6.7 rule 4);
//! - focusing an item without a slot (a reveal) scrolls the least that shows it.

use super::artwork::ArtworkWindow;
use super::layout::SlotLayout;

/// The result of a Left/Right step.
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Step {
    /// Focus moved to `index`; the row goes to `offset` (the same offset when nothing scrolls).
    Moved { index: i32, offset: f64 },
    /// The row's end in that direction: focus and offset stay.
    Edge,
}

/// The indexes a view needs at one offset. `faded` is `on_screen` minus `visible`: the cards that show only in the
/// margin under the edge fade (§2.3 rule 4).
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct RailWindows {
    /// Cards inside the safe area at a whole-slot offset (the rows' `ArtworkRow.Visible`).
    pub visible: ArtworkWindow,
    /// Every card that intersects the canvas, faded or not.
    pub on_screen: ArtworkWindow,
    /// `on_screen` plus one slot ahead (`ArtworkWindow.ForRail`, `ArtworkRow.WithEdges`): load order step 3 (§8).
    pub with_edges: ArtworkWindow,
    /// Two more slots ahead: load order step 4's prefetch in the focused row.
    pub prefetch: ArtworkWindow,
}

#[derive(Clone, Copy, Debug, PartialEq)]
pub struct RailModel {
    layout: SlotLayout,
    cards: i32,
    explore_all: bool,
    focus: i32,
    offset: f64,
}

impl RailModel {
    /// A rail of `cards` media cards, plus a trailing Explore all tile when `explore_all`, focused on its first item.
    pub fn new(layout: SlotLayout, cards: i32, explore_all: bool) -> Self {
        Self {
            layout,
            cards: cards.max(0),
            explore_all,
            focus: 0,
            offset: 0.0,
        }
    }

    pub fn layout(&self) -> &SlotLayout {
        &self.layout
    }

    /// Items, Explore all included.
    pub fn count(&self) -> i32 {
        self.cards + i32::from(self.explore_all)
    }

    /// Explore all's index, when the row has one.
    pub fn explore_all_index(&self) -> Option<i32> {
        self.explore_all.then_some(self.cards)
    }

    pub fn focus(&self) -> i32 {
        self.focus
    }

    pub fn offset(&self) -> f64 {
        self.offset
    }

    /// The focused item's slot at the current offset (0 … visible − 1).
    pub fn slot(&self) -> i32 {
        self.focus - self.layout.first_slot(self.count(), self.offset) as i32
    }

    /// An item's left edge in the row's content (screen x = `x(i)` − offset).
    pub fn x(&self, index: i32) -> f64 {
        self.layout.side_inset() + f64::from(index) * self.layout.pitch()
    }

    pub fn card_width(&self) -> f64 {
        self.layout.card_width
    }

    pub fn card_height(&self) -> f64 {
        self.layout.card_height
    }

    pub fn pitch(&self) -> f64 {
        self.layout.pitch()
    }

    /// The row's exact extent: side inset + count × pitch + trailing inset.
    pub fn extent(&self) -> f64 {
        self.layout.extent_width(self.count())
    }

    pub fn max_offset(&self) -> f64 {
        self.layout.max_offset(self.count())
    }

    /// The offset that shows `index` in `slot` (clamped, edge stops), without moving focus.
    pub fn offset_for(&self, index: i32, slot: i32) -> f64 {
        self.layout.offset_for_slot(index, slot, self.count()).1
    }

    /// Enter the row at `index` (clamped to the row) in `slot` where the row allows: a remembered card (§6.7).
    pub fn focus_at(&mut self, index: i32, slot: i32) -> f64 {
        self.focus = self.clamp_index(index);
        self.offset = self.offset_for(self.focus, slot);
        self.offset
    }

    /// Focus `index` from the current offset, scrolling the least that shows it (a reveal, or a jump within the row).
    pub fn focus_index(&mut self, index: i32) -> f64 {
        self.focus = self.clamp_index(index);
        self.offset = self
            .layout
            .scroll_offset(self.focus, self.count(), self.offset);
        self.offset
    }

    /// Left (`direction` < 0) or Right (> 0) from the current state.
    pub fn step(&mut self, direction: i32) -> Step {
        let count = self.count();
        let next = self.focus + direction.signum();
        if direction == 0 || count == 0 || next < 0 || next >= count {
            return Step::Edge;
        }
        self.focus = next;
        self.offset = self.layout.scroll_offset(next, count, self.offset);
        Step::Moved {
            index: next,
            offset: self.offset,
        }
    }

    /// The row's items changed (a refresh, or a return to a row that grew or shrank). Focus stays on its index,
    /// clamped to the new end (the neighbour rule, §6.2 rule 5; the caller re-focuses by identity when it can);
    /// the offset snaps into the new whole-slot range and keeps the focused item shown.
    pub fn set_count(&mut self, cards: i32, explore_all: bool) {
        self.cards = cards.max(0);
        self.explore_all = explore_all;
        self.focus = self.clamp_index(self.focus);
        let snapped = self.layout.snap_offset(self.count(), self.offset);
        self.offset = self.layout.scroll_offset(self.focus, self.count(), snapped);
    }

    /// The windows at `offset` (the current one, or any point of an animation).
    pub fn windows_at(&self, offset: f64) -> RailWindows {
        let count = self.count();
        let layout = &self.layout;
        let pitch = layout.pitch();
        let first = (offset / pitch).floor().clamp(0.0, f64::from(count)) as i32;
        let last =
            (((offset / pitch).ceil() as i32).saturating_add(layout.visible_slots)).min(count);
        let visible = ArtworkWindow {
            start: first.min(last.max(first)),
            end: last.max(first),
        };
        let with_edges = ArtworkWindow::for_rail(layout, count, offset, layout.canvas_width);
        let on_screen = ArtworkWindow {
            start: with_edges.start,
            end: self
                .on_screen_end(offset)
                .min(with_edges.end)
                .max(with_edges.start),
        };
        let prefetch = ArtworkWindow {
            start: with_edges.end,
            end: with_edges
                .end
                .saturating_add(2)
                .min(count)
                .max(with_edges.end),
        };
        RailWindows {
            visible,
            on_screen,
            with_edges,
            prefetch,
        }
    }

    pub fn windows(&self) -> RailWindows {
        self.windows_at(self.offset)
    }

    /// Card views the row needs at most, at any offset: every card that can intersect the canvas plus one ahead.
    pub fn pool_size(&self) -> i32 {
        let layout = &self.layout;
        let reach = ((layout.canvas_width + layout.card_width) / layout.pitch()).ceil() as i32;
        reach.saturating_add(1).min(self.count()).max(0)
    }

    /// Exclusive end of the cards that start left of the canvas's right edge.
    fn on_screen_end(&self, offset: f64) -> i32 {
        let left = super::net_max(0.0, offset) - self.layout.side_inset();
        let end = ((left + self.layout.canvas_width) / self.layout.pitch()).ceil() as i32;
        end.clamp(0, self.count())
    }

    fn clamp_index(&self, index: i32) -> i32 {
        index.clamp(0, (self.count() - 1).max(0))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    /// Home's v2 poster layout (LayoutTokens.Xbox poster slots): 92.5 epx cards, 108.5 pitch.
    fn home_v2_poster() -> SlotLayout {
        SlotLayout {
            canvas_width: 960.0,
            safe_inset: 48.0,
            visible_slots: 8,
            gap: 16.0,
            min_breathing: 6.0,
            card_width: 92.5,
            card_height: 138.5,
            breathing: 6.0,
        }
    }

    #[test]
    fn row_end_with_twenty_cards_and_explore_all() {
        let layout = home_v2_poster();
        let mut rail = RailModel::new(layout, 20, true);
        assert_eq!(rail.count(), 21);
        assert_eq!(rail.explore_all_index(), Some(20));
        assert_eq!(rail.extent(), 2370.5);
        assert_eq!(rail.max_offset(), 13.0 * rail.pitch());

        // Walk to card 19 from the start, then onto Explore all, then into the edge.
        for _ in 0..19 {
            assert!(matches!(rail.step(1), Step::Moved { .. }));
        }
        assert_eq!((rail.focus(), rail.offset()), (19, 12.0 * rail.pitch()));
        assert_eq!(rail.slot(), 7);
        assert_eq!(
            rail.step(1),
            Step::Moved {
                index: 20,
                offset: 1410.5
            }
        );
        assert_eq!(rail.step(1), Step::Edge);
        assert_eq!((rail.focus(), rail.offset()), (20, 1410.5));
        // The last card ends on the frame's end.
        assert_eq!(
            rail.x(20) + rail.card_width() - rail.offset(),
            layout.frame_end()
        );
        assert_eq!(rail.extent() - layout.canvas_width, rail.max_offset());

        // Back to card 19: inside the visible slots, nothing scrolls.
        assert_eq!(
            rail.step(-1),
            Step::Moved {
                index: 19,
                offset: 1410.5
            }
        );
        // Entering at card 19 in its remembered last slot, and at Explore all in slot 7.
        let mut entry = RailModel::new(layout, 20, true);
        assert_eq!(entry.focus_at(19, 7), 12.0 * entry.pitch());
        assert_eq!(entry.focus_at(20, 7), 1410.5);
        assert_eq!(entry.slot(), 7);
    }

    #[test]
    fn first_card_left_is_an_edge_stop_and_index_zero_restores_zero() {
        let mut rail = RailModel::new(SlotLayout::home_poster(), 20, false);
        assert_eq!(rail.step(-1), Step::Edge);
        rail.focus_at(12, 0);
        assert_eq!(rail.offset(), 12.0 * 108.0);
        rail.focus_index(0);
        assert_eq!(rail.offset(), 0.0);
        let mut short = RailModel::new(SlotLayout::home_poster(), 5, true);
        short.focus_at(5, 0);
        assert_eq!(short.offset(), 0.0);
        assert_eq!(short.step(1), Step::Edge);
        assert_eq!(
            RailModel::new(SlotLayout::home_poster(), 0, false).step(1),
            Step::Edge
        );
    }

    #[test]
    fn count_changes_keep_focus_shown_on_the_grid() {
        let mut rail = RailModel::new(SlotLayout::home_poster(), 20, true);
        rail.focus_at(20, 7);
        assert_eq!(rail.offset(), 1404.0);
        // The row came back three cards shorter: focus clamps to the new end, the offset to the new range.
        rail.set_count(17, true);
        assert_eq!((rail.focus(), rail.offset()), (17, 1080.0));
        // Longer again: nothing moves.
        rail.set_count(20, true);
        assert_eq!((rail.focus(), rail.offset()), (17, 1080.0));
        rail.set_count(3, false);
        assert_eq!(
            (rail.focus(), rail.offset(), rail.extent()),
            (2, 0.0, 58.0 + 3.0 * 108.0 + 38.0)
        );
        rail.set_count(0, false);
        assert_eq!((rail.focus(), rail.offset()), (0, 0.0));
    }

    #[test]
    fn windows_show_eight_fade_two_and_load_one_ahead() {
        let mut rail = RailModel::new(SlotLayout::home_poster(), 20, true);
        rail.focus_at(10, 3);
        let w = rail.windows();
        assert_eq!(w.visible, ArtworkWindow { start: 7, end: 15 });
        assert_eq!(w.on_screen, ArtworkWindow { start: 6, end: 16 });
        assert_eq!(w.with_edges, ArtworkWindow { start: 6, end: 17 });
        assert_eq!(w.prefetch, ArtworkWindow { start: 17, end: 19 });
        assert_eq!(rail.pool_size(), 11);
        let start = rail.windows_at(0.0);
        assert_eq!(start.visible, ArtworkWindow { start: 0, end: 8 });
        assert_eq!(start.on_screen, ArtworkWindow { start: 0, end: 9 });
        let end = rail.windows_at(rail.max_offset());
        assert_eq!(end.visible, ArtworkWindow { start: 13, end: 21 });
        assert_eq!(end.on_screen, ArtworkWindow { start: 12, end: 21 });
        assert!(end.prefetch.is_empty());
    }

    #[test]
    fn the_pool_covers_every_offset() {
        for layout in [
            SlotLayout::home_poster(),
            SlotLayout::home_landscape(),
            SlotLayout::calendar(),
            home_v2_poster(),
        ] {
            let rail = RailModel::new(layout, 40, true);
            let mut offset = 0.0;
            while offset <= rail.max_offset() {
                let w = rail.windows_at(offset);
                assert!(w.with_edges.len() <= rail.pool_size(), "{offset}");
                assert!(w.visible.start >= w.on_screen.start && w.visible.end <= w.on_screen.end);
                offset += 0.5;
            }
        }
    }
}
