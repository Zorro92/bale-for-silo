//! The continuous episode rail's season window (PM-Series-3, PM-Series-6 / TM-11).
//! The feed supplies season order and counts. Negative counts mean the season hasn't loaded;
//! zero is a successfully loaded, empty season.

use std::ops::Range;

pub const SEASON_LIMIT: usize = 5;

pub fn wanted(count: usize, shown: usize) -> Range<usize> {
    let length = count.min(SEASON_LIMIT);
    let start = shown.saturating_sub(SEASON_LIMIT / 2).min(count - length);
    start..start + length
}

/// Only the contiguous run containing the shown season can be navigated. A late response must
/// never open a shortcut across a season whose episodes are still unknown (FR-11).
pub fn loaded(counts: &[i32], shown: usize) -> Range<usize> {
    let range = wanted(counts.len(), shown);
    if counts.get(shown).is_none_or(|count| *count < 0) {
        return shown..shown;
    }
    let first = (range.start..shown)
        .rev()
        .find(|&season| counts[season] < 0)
        .map_or(range.start, |season| season + 1);
    let end = (shown + 1..range.end)
        .find(|&season| counts[season] < 0)
        .unwrap_or(range.end);
    first..end
}

pub fn cards(counts: &[i32], season: usize) -> Option<Range<i32>> {
    let count = *counts.get(season)?;
    if count < 0 {
        return None;
    }
    // Counts for the contiguous displayed run, with the leading placeholder count added by the view.
    let start = counts[..season].iter().map(|&count| count.max(0)).sum();
    Some(start..start + count)
}

pub fn season_at(counts: &[i32], index: i32) -> Option<usize> {
    (0..counts.len())
        .find(|&season| cards(counts, season).is_some_and(|range| range.contains(&index)))
}

/// PM-Series-6 / FR-11: shift the strip by the change in the anchor's index so it retains its slot.
pub fn offset_delta(old_index: i32, new_index: i32, pitch: f64) -> f64 {
    (f64::from(new_index) - f64::from(old_index)) * pitch
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn pm_series_3_and_4_cross_in_both_directions_and_stop_at_series_ends() {
        let counts = [1, 2, 3, 4]; // Specials, S1, S2, S3
        let s3e1 = cards(&counts, 3).unwrap().start;
        assert_eq!(season_at(&counts, s3e1 - 1), Some(2));
        assert_eq!(cards(&counts, 2).unwrap().end - 1, s3e1 - 1);
        assert_eq!(season_at(&counts, s3e1), Some(3));
        assert_eq!(season_at(&counts, -1), None);
        assert_eq!(season_at(&counts, 10), None);
        assert_eq!(season_at(&counts, 0), Some(0));
    }

    #[test]
    fn pm_series_6_evicts_beyond_five_and_stops_at_unloaded_boundaries() {
        let counts = [1, 2, -1, 4, 0, 6, 7, 8];
        assert_eq!(wanted(counts.len(), 0), 0..5);
        assert_eq!(loaded(&counts, 3), 3..6);
        assert_eq!(loaded(&counts, 4), 3..7);
        assert_eq!(loaded(&counts, 5), 3..8);
        assert_eq!(loaded(&counts, 7), 3..8);
        assert_eq!(loaded(&counts, 2), 2..2);
        assert_eq!(loaded(&[], 0), 0..0);
    }

    #[test]
    fn fr_11_prepend_and_evict_keep_the_focused_episode_in_its_slot() {
        let (index, offset, pitch) = (5, 400., 100.);
        for new_index in [2, 8] {
            let new_offset = offset + offset_delta(index, new_index, pitch);
            assert_eq!(
                f64::from(index) * pitch - offset,
                f64::from(new_index) * pitch - new_offset
            );
        }
    }
}
