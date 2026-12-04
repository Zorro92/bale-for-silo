//! Which cards load their art (ui-spec §B.5 "Decoded artwork in menus"): `ArtworkWindow`, `MenuArtworkBudget` and
//! `MenuArtworkPlan`.

use std::collections::HashSet;

use super::clamp_i64;
use super::layout::SlotLayout;

/// Cards `[start, end)` of a rail.
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct ArtworkWindow {
    pub start: i32,
    pub end: i32,
}

impl ArtworkWindow {
    pub fn len(&self) -> i32 {
        (self.end - self.start).max(0)
    }

    pub fn is_empty(&self) -> bool {
        self.len() == 0
    }

    pub fn contains(&self, index: i32) -> bool {
        index >= self.start && index < self.end
    }

    /// Cards intersecting a horizontal viewport, plus one slot ahead of its trailing edge.
    pub fn for_rail(layout: &SlotLayout, count: i32, offset: f64, viewport_width: f64) -> Self {
        if count <= 0 || viewport_width <= 0.0 {
            return Self::default();
        }
        let left = super::net_max(0.0, offset) - layout.side_inset();
        let pitch = layout.pitch();
        let start = clamp_i64(
            i64::from((((left - layout.card_width) / pitch).floor() as i32).wrapping_add(1)),
            0,
            i64::from(count),
        );
        let end = clamp_i64(
            i64::from((((left + viewport_width) / pitch).ceil() as i32).wrapping_add(1)),
            start,
            i64::from(count),
        );
        Self {
            start: start as i32,
            end: end as i32,
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum MenuArtworkPressure {
    Normal = 0,
    High = 1,
    OverLimit = 2,
}

/// 1 GiB the menus' decoded art never takes the app's usage into.
pub const RESERVE: i64 = 1024 * 1024 * 1024;

/// The cache's size: 5 % of the limit (2.5 % under pressure), never into the reserve; 0 over the limit.
pub fn capacity(limit: i64, pressure: MenuArtworkPressure) -> i64 {
    // C#'s unchecked long arithmetic.
    let room = limit.wrapping_sub(RESERVE).max(0);
    match pressure {
        MenuArtworkPressure::OverLimit => 0,
        MenuArtworkPressure::High => (limit / 40).min(room),
        MenuArtworkPressure::Normal => (limit / 20).min(room),
    }
}

pub fn headroom(limit: i64, usage: i64) -> i64 {
    limit
        .wrapping_sub(RESERVE)
        .max(0)
        .wrapping_sub(usage)
        .max(0)
}

#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub struct ArtworkSlot {
    pub row: i32,
    pub item: i32,
}

/// One row's geometry: its count, visible slots, visible window and window with its edge cards and one ahead.
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
pub struct ArtworkRow {
    pub count: i32,
    pub slots: i32,
    pub visible: ArtworkWindow,
    pub with_edges: ArtworkWindow,
}

#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct ArtworkPlan {
    pub visible: Vec<ArtworkSlot>,
    pub prefetch: Vec<ArtworkSlot>,
}

impl ArtworkPlan {
    /// Load order (§8 rule 6): the focused card, its row's visible cards, the other rows' visible cards top to
    /// bottom, every row's edge cards and one ahead; prefetch the row below's first viewport, two more slots in the
    /// focused row, then the row above.
    pub fn for_rows(rows: &[ArtworkRow], focus: Option<ArtworkSlot>) -> Self {
        let mut plan = Self::default();
        let mut shown = HashSet::new();
        let add = |target: &mut Vec<ArtworkSlot>,
                   shown: &mut HashSet<ArtworkSlot>,
                   row: i32,
                   begin: i32,
                   end: i32| {
            let Some(geometry) = usize::try_from(row).ok().and_then(|r| rows.get(r)) else {
                return;
            };
            let mut item = begin.max(0);
            while item < geometry.count.min(end) {
                let slot = ArtworkSlot { row, item };
                if shown.insert(slot) {
                    target.push(slot);
                }
                item += 1;
            }
        };
        let row_of = |row: i32| usize::try_from(row).ok().and_then(|r| rows.get(r));

        if let Some(f) = focus
            && let Some(geometry) = row_of(f.row)
            && geometry.visible.contains(f.item)
        {
            add(
                &mut plan.visible,
                &mut shown,
                f.row,
                f.item,
                f.item.wrapping_add(1),
            );
            let window = geometry.visible;
            add(
                &mut plan.visible,
                &mut shown,
                f.row,
                window.start,
                window.end,
            );
        }
        for (row, geometry) in rows.iter().enumerate() {
            let w = geometry.visible;
            add(&mut plan.visible, &mut shown, row as i32, w.start, w.end);
        }
        for (row, geometry) in rows.iter().enumerate() {
            let w = geometry.with_edges;
            add(&mut plan.visible, &mut shown, row as i32, w.start, w.end);
        }

        if let Some(anchor) = focus
            && let Some(geometry) = row_of(anchor.row)
            && geometry.visible.end > geometry.visible.start
        {
            let next = anchor.row.wrapping_add(1);
            if let Some(below) = row_of(next) {
                add(&mut plan.prefetch, &mut shown, next, 0, below.slots);
            }
            let end = geometry.with_edges.end;
            add(
                &mut plan.prefetch,
                &mut shown,
                anchor.row,
                end,
                end.wrapping_add(2),
            );
            let previous = anchor.row.wrapping_sub(1);
            if let Some(above) = row_of(previous) {
                add(&mut plan.prefetch, &mut shown, previous, 0, above.slots);
            }
        }
        plan
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn windows_cover_edges_and_one_ahead() {
        let layout = SlotLayout::home_landscape();
        let w = |count, offset, viewport| ArtworkWindow::for_rail(&layout, count, offset, viewport);
        assert_eq!(w(20, 0.0, 960.0), ArtworkWindow { start: 0, end: 6 });
        let pitch = layout.pitch();
        assert_eq!(
            w(20, 3.0 * pitch, 960.0),
            ArtworkWindow { start: 2, end: 9 }
        );
        assert_eq!(
            w(20, layout.max_offset(20), 960.0),
            ArtworkWindow { start: 15, end: 20 }
        );
        assert_eq!(w(20, 0.0, 0.0), ArtworkWindow::default());
    }

    #[test]
    fn plan_loads_focus_first_then_prefetches() {
        let row = |count, start, end| ArtworkRow {
            count,
            slots: 4,
            visible: ArtworkWindow { start, end },
            with_edges: ArtworkWindow {
                start,
                end: end + 1,
            },
        };
        let rows = [row(10, 0, 4), row(10, 2, 6), row(10, 0, 0)];
        let plan = ArtworkPlan::for_rows(&rows, Some(ArtworkSlot { row: 1, item: 3 }));
        assert_eq!(plan.visible[0], ArtworkSlot { row: 1, item: 3 });
        assert_eq!(plan.visible[1], ArtworkSlot { row: 1, item: 2 });
        // Row 2's edge card 0 already loads with the visible ones; its prefetch starts after it.
        assert!(plan.visible.contains(&ArtworkSlot { row: 2, item: 0 }));
        assert_eq!(plan.prefetch[0], ArtworkSlot { row: 2, item: 1 });
        assert!(plan.prefetch.contains(&ArtworkSlot { row: 1, item: 8 }));
    }

    #[test]
    fn budget_scales_with_the_limit() {
        let limit = 3328 * 1024 * 1024;
        assert_eq!(capacity(limit, MenuArtworkPressure::Normal), limit / 20);
        assert_eq!(capacity(limit, MenuArtworkPressure::High), limit / 40);
        assert_eq!(capacity(limit, MenuArtworkPressure::OverLimit), 0);
        assert_eq!(capacity(RESERVE, MenuArtworkPressure::Normal), 0);
        assert_eq!(headroom(limit, limit), 0);
    }
}
