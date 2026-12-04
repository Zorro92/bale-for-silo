# Archive: v1 layout rules (NOT the spec)

**Do not take rules, numbers or decisions from this file.** The spec is `docs/ui/ui-spec.md` (layout and look) and
`docs/ui/behavior-spec.md` (input and focus). This file keeps the v1 material that was removed from `ui-spec.md` on
2026-12-04 so the code that still implements it can be read and compared while its pages move to layout v2
(`ui-spec.md` §B.6 lists which pages are moved). The full pre-cleanup spec is the Git tag `ui-spec-v1-final`.

## v1 Rail sizing rule (settled 12-01, owner; Calendar first)

Rail card sizes are derived, not copied. Inputs per rail: resting card count n, gap g, minimum breathing room b,
card aspect. Safe width W = canvas − 2 × safe inset (Xbox 960 − 2 × 48 = 864 epx).

- card width = floor to 0.5 of (W − 2b − (n − 1) g) / n; card height from the aspect (posters 2:3)
- leftover breathing = (W − n × width − (n − 1) g) / 2, equal on both sides
- 0.5 epx steps are whole pixels at 1080p (1 epx = 2 px, 4 px at 4K), so no edge is rounded unevenly
- b covers the focused card's 1.05 growth and glow, so the resting cards stay inside the safe lines even when focused
- art is requested at the card's pixel size (2 × epx), so the app never resamples posters

Platform-independent: on tvOS (1920 pt canvas, Apple's 80 pt side inset, 40 pt gap, n 6, b 0) the rule gives
tvOS's own 260 pt Calendar card. Apple HIG Layout: "Inset primary content 60 points from the top and bottom of the
screen, and 80 points from the sides" and "Make partially hidden content look symmetrical". Android TV's 5 %
overscan margin is 48 × 27 dp, the same as Xbox; Android's Calendar already uses 124 dp cards (18 dp gap,
`TvCalendarScreen.kt:1409-1411`).

| Rail | n | gap | b | card | resting span |
|---|---|---|---|---|---|
| Calendar day shelf | 6 | 20 | 10 | 124 × 186 | 58..902 epx (c624644c, console-checked 0.2.881) |
| Home and library poster rows | 8 | 20 | 10 | 88 × 132 (unchanged size) | 58..902 epx (fbef9305…d7cb2f76, console-checked 0.2.885) |
| Home and library landscape rows | 4 | 20 | 10 | 196 × 109 (was 180 × 100) | 58..902 epx (fbef9305…d7cb2f76, console-checked 0.2.885) |
| Detail, Search People, Request Detail, cast | to decide | | | | |

Scrolling (all rails using the rule): rest = slot grid; focus walks the visible slots; past slot n (or slot 1) the
rail moves exactly one pitch (card + gap); the scroll offset is always a whole number of pitches, so the end looks
like the start; index 0 restores offset 0. Rows of n or fewer cards never move.

## v1 Vertical rule (owner 12-02; draft, Detail first screen first)

Counterpart of the rail rule for heights. Anchor the top block to the top safe line + margin and the first row's bottom
(captions + focus growth) to the bottom safe line − margin; element heights come from the type ramp (lines × size ×
Inter line spacing); every fixed gap is a multiple of one spacing unit (e.g. 4 epx, rounded to 0.5); a single flexible
gap (between the actions/season row and the first row) absorbs differences between first-row kinds; logo slot = a
2-line text title's height so logo and text titles take the same space; the Detail shift = bar top + bar height + one
unit. Tests fail if a first-row kind doesn't fit. Replaces hand-tuned constants (first build 60f56056 used them).

## v1 Page model (owner 12-02)

Every page's first screen: top region (bar on landing pages; shifted out of view on Detail) → info box, top-anchored
right under it, fixed maximum size (title/logo slot = 2 title lines, 1 metadata line, up to 3 synopsis lines, 1 credit
line, video-details strip) → middle, computed (Detail: actions row under the info box; series: season row directly
above the rail; one flexible gap between) → exactly one complete rail, bottom-anchored (focused footprint on the bottom
safe line − margin, left edge on the 58 epx frame). No peeking next-row heading: the next row is reached by scrolling.
Same on Home, library landings and Detail, so opening Detail = the bar sliding away + the middle gaining actions.

Update (owner 12-02, after 0.2.893): no shift on Detail (info box stays at the landing top; the bar fades out);
first rows aligned by their headings on one fixed line (tallest row kind must fit); section gaps restored inside the
info box (title · meta/synopsis/credit · video strip · actions); episode metadata shows "TV Show" + genres, no
Season/Episode; backdrop + info box live in a shell-owned layer reused when Detail opens from a landing page (no
re-decode). Owner 12-02 (mockups, final): title/logo slot top = bar bottom + one section gap (68 epx) on landing and
Detail; 8 epx section gaps; one landscape size everywhere (4 slots × 196) incl. Detail episodes/trailers (fits with
~2 epx spare); row headings on one line per page type, so art tops align and only bottoms differ (confirmed on the
Home mockup, option A); Detail first row hangs from the heading line (spare space at the bottom); poster rows never
first on Detail: cast, else trailers, then More Like This; one poster size everywhere; Home's larger middle band
accepted. Built fd7d61cc, console-checked 0.2.894 (12-02 night): info box reused Home→Detail (counters), positions
match the mockups, demo-title trailers-first fits; peek fixed 661a18dd (checked 0.2.896).

## v1 → v2 changes (was "Replaces when accepted", B.3)

Title at y = 68 (bar-derived), text on the safe line while cards sit at 58, focus zoom with per-rail breathing,
hand-picked card counts, TMDB pill (→ ★), VERSION/AUDIO/SUBTITLES strip (→ one plain details line + "…" menu).

## v1 page frames (was §4, draft)

For each frame: top inset, sides, what scrolls, where the first focus lands, and what Back does.

| Frame | Pages | Top | Sides | Notes |
|---|---|---|---|---|
| Landing | Home, library Browse | marquee, 0 offset (D2) | 48 | marquee mirrors focus |
| Under the bar | Calendar, Watchlist, Favorites, Collections | `SkylineTopBarClearance` 94 | 48 | |
| Detail | movie and series Detail, Request Detail | hero | 48 | first screen pinned; the focused section is centred (D7) |
| Pushed catalog | History, Section catalog, Collection detail | title | 48 (D4) | |
| Full screen | Search (D5, follow-up pending) | | 48 | no top bar, like Detail |
| Settings | Settings, Accounts | | 48 | rail and content |

## v1 component values (was §5, draft)

- **MediaCard** (`Themes/MediaCards.xaml`): the variants (poster, Home thumb, grid, Detail poster, episode, trailer,
  cast circle), caption gaps 11 / 7 / 8, one focus treatment (scale 1.05, glow, caption brightens), caption
  alignment per family (D3).
- **MediaRail** (`Controls/MediaRail.xaml`): the header variants (Section 18, Request 15 + eyebrow), gaps, bleed,
  scroll pinning (index 0 → offset 0).
- **MediaGrid** (`Services/MediaGrid*.cs`): the presets (grid posters, catalog, Watchlist / Favorites 8 dense,
  Search), 20 / 30 gaps.
- **Section header and eyebrow**: sans 18, request 15, mono eyebrow (D9).
- **Marquee**: Home full-bleed and library compact.

## Old section numbers (§6 → behavior-spec.md, 12-03)

| Was (ui-spec) | Now |
|---|---|
| §6.1 Concepts | behavior-spec §1 Concepts |
| §6.2 rules 1, 2, 3 | FR-1, FR-2, FR-4 |
| §6.2 rules 4, 5 | FR-5, FR-6 / FR-7 |
| §6.2 rule 6 (Back order) | BK-1 … BK-3 |
| §6.2 rule 7 (return restores exactly) | RT-3, RT-7 |
| §6.2 rule 8 (scrolling follows focus) | FR-8 |
| §6.2 rule 9 (top bar) | TB-1 … TB-6 |
| §6.3 Page maps | §6 (PM-*) |
| §6.4 Player | §10 (PL-*) |
| §6.6 Owner answers | FR-3, BK-1.4, PM-Grid-2, PM-Movie-2 |
| §6.7 rules 1–3 (one store, written as focus moves, identity keys) | RT-1, RT-2 |
| §6.7 rule 4 (position computed, never saved) | RT-3 |
| §6.7 rule 5 (changed data) | RT-4 |
| §6.7 rule 6 (lifetime) | RT-6 |
| §6.7 rules 7–9 (debug readout, what goes away, tests) | Bale notes: `docs/rust-port.md` "Rail model" |
| §6.7 rule 10 (rows own their geometry) | ui-spec §2.3 rule 7 (12-04) |
| §7 Motion | behavior-spec §11 Timing (TM-*) |
| §5 Components | ui-spec §B.4 (12-04) |
| §8 State and memory | ui-spec §B.5 (12-04) |
| §2.6 Porting notes | ui-spec §2.5 (12-04) |
