# Bale UI specification

Status: Bale's own opinionated TV design (owner 2026-12-02), written so a designer, a person or an agent can derive
every layout number instead of tuning it by hand. Committed 2026-12-02; presented to Silo's UI/UX lead when they
are ready (they work per surface: phone, tablet and TV each have their own design language).

The file has two layers:

- **Part A, Foundation (any surface):** platform inputs, tokens and formulas. Nothing in it is TV-specific; a phone or
  tablet spec could reuse it with its own surface rules.
- **Part B, TV surface (Bale):** how Bale's pages use the foundation: hero, rows, focus, overlays and each page.

Code follows this file. When the two disagree, one is a bug: fix the code, or change this file on purpose.

## 0. How to change the UI (owner rule 2026-12-02)

1. **Spec first.** A UI change starts here: change a token or rule, never a number in XAML.
2. **Render.** Re-render with the generators (`docs/ui/ui-layout-gen.py` for Home, library and Detail,
   `docs/ui/ui-layout-pages.py` for the other pages, `docs/ui/ui-layout-overlays.py` for dialogs and menus;
   `uv run python -I docs/ui/ui-layout-gen.py xbox|tvos|roku [peek]`, with Python 3.12 or later). The generators
   write HTML to the current directory. Set `BALE_MOCK_DATA` to a private JSON file containing the sample
   artwork, titles, captions and other content. Artwork and font paths may be relative to that file.
   Keep the data and renders containing it out of Git. With the variable unset, the scripts draw neutral
   placeholders. The default renders show the row-end fade and put Pill badges (the server-setting look) on every poster.
3. **Approve.** The owner approves the render.
4. **Build.** Code reads every size from `LayoutTokens` (Bale.Core), computed from the platform inputs with
   the same formulas; tests compare it with the generator's numbers.

Units: epx (effective pixels, 960 × 540 canvas at 1080p). Sources: an owner decision (dated), platform guidance, or
the official Silo apps (silo-apple/silo-android, file:line). Before copying something an official app removed or
restricted, read the upstream commit and note its reason (owner 12-02: platform trade-offs are not binding).

## 1. Principles

1. **Geometry first.** Every number derives from the platform inputs plus named tokens (Part A); nothing is placed
   by eye. Bale follows its own design; the official apps remain the reference for behaviour and features.
2. **The safe area is a boundary** for everything that matters: text, controls and the cards a row is built around,
   including their focus ring. Only art, fades and hints live in the margin.
3. **Nothing moves that doesn't have to.** The hero sits in the same place on Home, library pages and Detail; rows
   start on one shared line.
4. **Designed for everyone, not power users.** Labelled buttons, plain words, details on demand ("…", reader).
5. **One component per job.** A rail is a MediaRail, a grid a MediaGrid, a dialog a SkylineModalDialog; a fix in one
   place fixes every screen.
6. **Playback owns memory.** Menus tear down during playback and rebuild on exit (owner 2026-11-30).
7. **Fit the console.** Every design choice is checked against the measured memory and GPU limits.

# Part A: Foundation (any surface)

## 2. Platform inputs, tokens and formulas

### 2.1 Platform inputs

A platform supplies only its canvas W × H, its safe insets (side, top) and its rounding step (the smallest value
every scale it uses turns into whole pixels). Everything else derives.

| Platform | Canvas | Safe insets | Step |
|---|---|---|---|
| Xbox (Bale) | 960 × 540 epx (×2 at 1080p, ×4 at 4K) | 48 / 27 epx | 0.5 |
| Android TV | 960 × 540 dp | 48 / 27 dp | 0.5 |
| tvOS | 1920 × 1080 pt | 80 / 60 pt | 1 |
| Roku | authored 1920 × 1080 px, shown ×2/3 at 720p | 96 / 54 px (action-safe) | 3 |

Roku's step of 3 makes every position whole at 720p; the generator checks it. Details and sources: §2.6.

### 2.2 Tokens

**Unit:** u = H ÷ 270 (Xbox 2 epx, tvOS and Roku 4). All tokens are multiples of u, snapped down to the step.

| Token | Value | Xbox epx |
|---|---|---|
| Gaps S / M / L | 4u / 8u / 12u | 8 / 16 / 24 |
| Text caption / body / heading / page title / dialog title | 5u / 6u / 8u / 12u / 10u | 10 / 12 / 16 / 24 / 20 |
| Line heights caption, body / heading / page title / dialog title | 8u / 10u / 14u / 12u | 16 / 20 / 28 / 24 |
| Button, menu row | 20u | 40 |
| Button icon box (= body text, so the glyph sits near the cap height) | 6u | 12 |
| Tab, pill, top bar | 14u | 28 |
| Logo slot (max) | 40u | 80 |
| Focus ring | 1u line at 2u offset, reach 3u | 2 / 4 / 6 |
| Corners: card / poster / dialog and panel | 6u / 3u / 8u; pills = half their height; ring = card corner + offset | 12 / 6 / 16 |
| Card minimum widths: poster / wide / cast / calendar wide | 44u / 96u / 44u / 72u | 88 / 192 / 88 / 144 |
| Card badges | from the server's card-overlays document × card width ÷ 185 (§2.3 rule 5); no Bale tokens | — |
| Menu panel width | 128u | 256 |
| Aspects | posters 2:3, wide cards 16:9, cast photo square | |
| Counts | hero synopsis 2 lines; one text line under every card (cast: name + role) | |

**Font** (owner 12-02): Inter (Inter Variable, bundled), for every text style except card badges (Plus Jakarta Sans, as on the web; §2.3 rule 5), including text inside buttons (XAML
buttons don't inherit the page font, so each one names it). Compared on real pages and rejected: Figtree (no Greek,
Cyrillic or Vietnamese, 9 % smaller lowercase), Manrope (harder to read), plus 15 other open fonts checked for
coverage. The BALE wordmark is artwork, not UI text. Mixed-case labels next to icons use the optical centre (§B.1).

**Colours** (fixed values, one table):

| Use | Value |
|---|---|
| Page background | #0C0D10 |
| Text primary / secondary / tertiary (also picker details) / quaternary | #FFFFFF / #D6D6D6 / #C8CCD2 / #8A8E96 |
| Accent (selection check, release dot) | #2BB3E8 |
| Destructive | #D22F3F on light, #FF6B78 on dark |
| Surfaces: dialog / panel | #1B1D22 / #1C1E23 |
| Floating-surface shadow (dialog card, menu panel; as in the approved renders) | black 50 %, offset 6u down, 20u blur (Xbox 12 / 40 epx) |
| Fills on dark: rest / pill / selected tab | white 6 % / 10 % / 14 %; focused = white with #111 text |
| Progress tint (watched share inside the white primary button) | #C9CCD2 |
| Scrims: dialog / menu | black 62 % / 40 % |
| Badge ground | the style's own fill; bare-text styles get the edge scrim (black 85 % → 60 % → 0 over 3 badge heights) |
| Edge fade | one fixed mask per row/grid (§2.3 rule 4): opaque inside the safe area, linear to 0 across the margin to every screen edge, the same on all four sides; a capped menu's hint is half of the row it cuts, fading linearly from opaque to 0 |

### 2.3 Formulas

1. Content edge = safe line + focus reach (Xbox 54 / 906). Text, headings and cards all align on it; a focused
   ring ends exactly on the safe line.
2. Cards: each kind has a minimum width (poster 44u, wide 96u, cast 44u, calendar wide 72u); count n = how many fit in the content
   width with gap M; width = exact fill, snapped (Xbox: 8×92.5 posters, 4×201 wide, 8×92.5 cast). Heights from the
   aspect ratio (2:3, 16:9; cast photo = width snapped to u).
3. First-row line = safe bottom − tallest first row of any page that shows the info box (Xbox 314.5). Row tops align
   on it on every page. Bottoms differ (cast ends 482.5, episodes 495.5).
4. Edge fade (owner 12-02, made symmetric and seamless 12-03): every scrolling row and grid sits under one fixed
   opacity mask, not a per-card effect. The mask is fully opaque inside the safe area (so focus rings, which end on
   the safe line, are never dimmed) and falls linearly to 0 across the margin, from each safe line to the screen edge it
   faces, the same on every edge (owner 12-03): right and left for rows, bottom and top for grids. No special cases: a
   grid under a fixed header uses the same top ramp at the safe top line (content should never reach it; watch for any
   that does). Cards move under the mask, so a card leaving or entering on either side fades continuously with no visible
   line or step, and a card scrolled past the left edge fades exactly like the next card on the right. The hint
   card on the right is just the next card in its slot; it lives only in the margin, so a TV that crops the margin
   loses only the hint. Rejected: hard cut at the screen edge (chops titles), cut at the safe line (no hint), and
   the first build's per-card 50 % → 0 fade starting at the safe line (left side vanished, a visible line mid-scroll).
5. Card badges (owner 12-03: "no reason the badges should deviate from what I see on the Web"): Bale draws card
   overlays exactly as Silo's settings say and as the web client draws them; no Bale floors, sizes or deviations.
   - Source: the profile's `ui.card_overlays` document, else the server default (`defaults.card_overlays` from the
     overlay-config endpoint); `ui.card_overlays_enabled` turns badges off (the watch-status corner stays). Rules:
     silo-server `docs/architecture/card-overlays.md` and schema `contracts/settings/v1/schemas/card-overlays.json`;
     look: the web renderer (`web/src/lib/overlays/presets.ts`, `style.ts`, `components/overlays/overlayScale.ts`).
     Bale only reads the document, never writes it.
   - All of it: preset, `style` overrides (size, shape, colours, border width, weight, uppercase, shadow), padding
     rules, per-badge `items` (enabled, position, order, accent, icon, uploaded images), combined-badge hiding,
     positions and per-corner limits, the watch-status corner.
   - Scale: every length is authored at the 185-unit reference poster and scales by card width ÷ 185 (on Bale's
     92.5 epx poster ×0.5: Pill text 10 → 5 epx, stack gap 4 → 2 epx, edge inset 8 → 4 epx, border 1 → 0.5 epx =
     1 px at 1080p). Wide cards use the reference size (web "fixed" mode), i.e. the same badge size as a reference
     poster; on Bale that is the poster's ×0.5 (owner 12-03 picked the same live).
   - Text box: line height = font size (web `leading-none`), caps centred; tracking as the preset says.
   - Reference measured on the web client 12-03 (server default; the test profile has no own style): preset
     Classic. At a 183 px poster: Plus Jakarta Sans 600, 9.89 px, uppercase, tracking 0.025 em, line height = font
     size, padding 1.98 × 7.91 px, badge height 14.84 px, stack gap 3.95 px, inset 7.9 px, border 0.5 px white 15 %
     (one device pixel at DPR 2), fully round, fill black 60 %, white text, no shadow. On Bale's 92.5 epx poster
     that is 5 epx text, 1 × 4 epx padding, 7.5 epx tall, 2 epx gap, 4 epx inset, a 1 px hairline at 1080p.
     Font: card badges use the web's badge font, Plus Jakarta Sans (OFL, bundled), not Inter (owner 12-03); only
     badge text on artwork, so menus and every other text style keep Inter and no layout token changes.
   - The live picks of 12-03 (5 epx, 1 epx gap, Pill 0.3 em) were made against Bale's non-matching rendering and
     are superseded by this rule; re-check on the console once the renderer matches.
6. Rounding: every derived value is snapped down to the step. On rows, centre the leftover space on the platform
   grid. If one step remains after the split, it goes on the trailing side (Roku positions stay multiples of 3).

### 2.4 What each surface decides

Card kinds and their minimum widths, which rows a page shows, the info box contents, the focus model (ring and
D-pad here; touch on phones) and the overlay types. Part B is Bale's TV answer.

### 2.5 Current build (v1, being replaced)

Bale's code still implements the rules below until each page moves to `LayoutTokens` (§B.4). Kept so the code
and this file can be compared during the move.

#### v1 Rail sizing rule (settled 12-01, owner; Calendar first)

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

#### v1 Vertical rule (owner 12-02; draft, Detail first screen first)

Counterpart of §2.1 for heights. Anchor the top block to the top safe line + margin and the first row's bottom
(captions + focus growth) to the bottom safe line − margin; element heights come from the type ramp (lines × size ×
Inter line spacing); every fixed gap is a multiple of one spacing unit (e.g. 4 epx, rounded to 0.5); a single flexible
gap (between the actions/season row and the first row) absorbs differences between first-row kinds; logo slot = a
2-line text title's height so logo and text titles take the same space; the Detail shift = bar top + bar height + one
unit. Tests fail if a first-row kind doesn't fit. Replaces hand-tuned constants (first build 60f56056 used them).

#### v1 Page model (owner 12-02)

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
re-decode). Owner 12-02 (mockups, final): title/logo slot top = bar bottom + one section gap (68 epx) on landing and Detail; 8 epx section gaps; one landscape size everywhere (4 slots × 196) incl. Detail episodes/trailers (fits with ~2 epx spare); row headings on one line per page type, so art tops align and only bottoms differ (confirmed on the Home mockup, option A); Detail first row hangs from the heading line (spare space at the bottom); poster rows never first on Detail: cast, else trailers, then More Like This; one poster size everywhere; Home's larger middle band accepted. Built fd7d61cc, console-checked 0.2.894 (12-02 night): info box reused Home→Detail (counters), positions match the mockups, demo-title trailers-first fits; peek fixed 661a18dd (checked 0.2.896).


### 2.6 Porting notes (any platform)

The spec is written in canvas units so a port reproduces it from its own numbers. A port supplies only:

1. **Canvas** and how it is scaled to real pixels (sets the rounding step: the smallest value every scale turns into
   whole pixels).
2. **Safe insets** from its platform's own guidance. Text and controls use the text-safe inset; art and peeking cards
   may cross it.
3. Nothing else: gaps, card counts, aspect and breathing room come from this spec, so sizes and scrolling follow.

| Platform | Canvas | Scaled to | Rounding step | Side / top inset (platform guidance) |
|---|---|---|---|---|
| Xbox (Bale) | 960 × 540 epx | ×2 at 1080p, ×4 at 4K | 0.5 epx | 48 / 27 epx, 5 % (Microsoft TV-safe area) |
| tvOS | 1920 × 1080 pt | ×1, ×2 on Apple TV 4K | 1 pt | 80 / 60 pt (Apple HIG Layout) |
| Android TV | 960 × 540 dp | about ×2 | 0.5 dp | 48 / 27 dp, 5 % overscan (Android TV design: Layouts) |
| Roku | 1920 × 1080 px (`ui_resolutions=fhd`) | ×1 at FHD; ×2/3 on HD devices (SceneGraph autoscaling) | 3 px (Roku: "positioning items on 3-pixel boundaries, and specifying width, height, and spacing values that are divisible by three") | action-safe 96 / 53 px (90 %), title-safe 192 / 106 px (80 %) |

Notes:
- Rows and grids (§6.7 rule 10): Xbox replaces the stock ListView/GridView in rows with Bale's own slot panel,
  driven by a Rust rail model in `native/bale-core`
  (stock lists estimate their extent from realized items and move the scroll offset when the estimate changes; they
  also scroll on focus by themselves). tvOS (UICollectionView with a fixed layout) and Android TV (a lazy row with
  fixed item sizes) can meet the rule with their stock lists as long as positions come from the slot grid.
- Roku is the only platform that separates a text-safe zone (80 %, 10 % per side) from an action-safe zone (90 %,
  5 % per side, the same as Xbox and Android TV). The rule's "safe inset" for critical text on Roku would be the
  title-safe 192 px, unless the Roku maintainers decide the action-safe zone is enough on modern TVs.
- The official Roku app copies tvOS's point values directly (`silo-roku components/theme/tokens.bs`: 80 px content
  inset, 40 px gap, 176 × 264 posters), so its content starts 16 px nearer the edge than Roku's own action-safe line (80 vs 96 px) and well outside the
  title-safe line (192 px).
- Units convert by the canvas ratio only: epx = dp = tvOS pt ÷ 2 = Roku FHD px ÷ 2.
- Sources (checked 2026-12-01): Apple HIG Layout (developer.apple.com/design/human-interface-guidelines/layout);
  Android TV design, Layouts (developer.android.com/design/ui/tv/guides/styles/layouts); Roku "Streaming Store
  graphics" › Safe zones (developer.roku.com/dev/docs/graphics) and "Specifying display resolution" › Autoscaling
  guidelines (developer.roku.com/dev/docs/specifying-display-resolution).
- To check: Microsoft's GDK "screen areas" page (devdocs.xbox.com) gives a different 1080p title-safe area (1720 × 1000,
  i.e. 50 / 20 epx) from the UWP 48 / 27 epx that Bale uses; confirm which applies to UWP apps.
- Conformance test every port can run: for each rail, n resting cards plus focus growth inside the safe insets;
  start and end of a scrolled row on the same slot grid.


# Part B: TV surface (Bale)

## B.1 Hero and rows

1. Info box hangs from that line: L gap, buttons (Detail only; the band stays empty on landings), M, details line,
   S, synopsis (2 lines, half the content width), S, metadata, M, logo slot. Logo slot = space down from the top
   bar's bottom + M, max 40u, identical on every page, so the hero never moves. Every band keeps its place when
   its text is empty or short (no synopsis: the details line stays on its own line, nothing moves up).
2. One line of text under every card (cast: name + role). Labels on buttons; overflow (audio, subtitles,
   quality, mark watched) in "…", opened as a panel on the right content edge, bottom level with the buttons.
3. Backdrop (tied to the grid): with C = content width, it spans from x = L + C/4 (where the horizontal scrim stops
   being opaque, so no hidden pixels are decoded) to the right screen edge, and from the top edge to the first-row
   line + 4M (Xbox: x 267–960, 693 epx wide; replaces the hand-picked 70 % of the screen width). Scrims: horizontal scrim opaque to L + C/4, 60 % at L + C/2,
   clear at L + 3C/4; vertical scrim clear to the details line, 85 % at the first-row line, opaque 4M below it.
   Person pages use no backdrop.

**Decided 12-02:** Home's button band stays empty (A: hero identical to Detail, nothing moves). Posters: 8 across (92.5×138.5; owner 12-02: at 9 the badges cover too much); this lifts the first-row line to 314.5
so the hero synopsis is 2 lines (owner 12-02; every synopsis opens in full) and the logo slot stays 66 tall (render v10-p8-pages).
Xbox numbers: first-row line 314.5; logo 72.5–138.5, metadata 154.5, synopsis 178.5–210.5, details 218.5, buttons 250.5–290.5.
Badges: as the server's card-overlays settings say, drawn like the web client (§2.3 rule 5).

Buttons and pills with an icon: the icon box is the body text size (6u, 12 epx). The icon box's centre and the label's
optical centre sit on the button's centre line. Labels stay in mixed case (owner 12-02); the optical centre is halfway
between the middle of the capitals and the middle of the lowercase, (cap height + x-height) / 4 above the baseline,
with both heights read from the font (§2.2 Font), never a hand-tuned margin.

Resume progress (owner 12-03, "Tint"; replaces the bar band): the Resume/Play button keeps the standard 20u height
like every other button. Its watched share is shown as a tint inside the button: from the left edge to
(watched fraction × button width), the white button fill becomes the progress tint (#C9CCD2), clipped by the
button's own rounded outline; the label, icon and text colours do not change. The row stays 20u tall and the gap
below it stays L. No progress: plain white button.

Row headings on Detail show a count after the title when the row holds more items than its visible slots and its
full list is already loaded (cast, trailers): body size, tertiary colour, one S gap. More Like This asks for twelve
titles and carries no total, so it shows no count. A count never costs an extra request.

Details line, every page with the info box (owner 12-02): "<credit> · <audio language> <channels> · Subtitles off|<language>
· HD|4K", parts the page doesn't know are left out (a landing may not know the default audio or subtitle track); never
codec names (EAC3, AC3, AAC…), which stay in the selectors and badges. Focus on landings: the info box (synopsis
included) is not focusable; only Detail's synopsis opens the reader.

## B.2 Pages

1. Other pages (renders v12-grids, v12-other; generator docs/ui/ui-layout-pages.py imports the tokens):
   page header = title (12u on a 14u line) one L gap under the top bar, with the page's controls (sort/filter pills,
   Play all, search filters) right-aligned on the same line; grids use the rail's card size (8×92.5 posters, badges
   on) and are bottom-anchored so the last full row ends one M gap above the safe bottom and the next row fades in
   the margin, the vertical twin of rule 6; A–Z becomes a "Jump to letter" control (no side strip, so grids keep
   the rail size). Calendar (owner 12-02, option A, render v14-calendar-A): agenda. Title line = "This Week" + day pills
   (Mon 1 … Sun 7, dot = releases, selected = filled) + a type filter pill, right-aligned. Below, days with releases
   as rows of 5 wide cards (min width 72u → 157.5×88.5 on Xbox; title + "S3 E5 · 9:00 PM" caption), bottom-anchored
   like grids: two full days on screen, the next day fades in the bottom margin. Rejected: day tiles (v12) and
   stretched tiles with thumbnails (v13), one poster row (v14-B). Person (owner 12-02, option 2, render v15-person-options): plain background (no title backdrop, the
   page is about the person); the info box with the round photo in the logo slot and the name beside it, birth
   details, 2-line bio (opens in full), details line ("Actor · N titles in your library"); first row "In Your
   Library" with type filter pills on the heading line (All N first, then Movies / Series / Music / Audiobooks
   only when nonzero, as Bale already loads them). Silo returns library titles only, so no not-in-library cards. Settings: categories in the first quarter, rows (label, value, ›) in the
   rest, a help line under the rows. Search: field (half width) and type filters on one line, results grid.

## B.3 Overlays

1. Overlays (render v16-overlays; generator docs/ui/ui-layout-overlays.py): the page behind shows no focus ring.
   Dialogs (reader, confirmations): 62% scrim, card half the content width, centred on the safe area, padding L,
   corner 8u, title 10u on a 12u line, body text left-aligned for long text; buttons split the inner width (a single
   button is half of it, centred) (Xbox: inner width 426 − 2L = 378, so one button is 189 epx; two are (378 − M) / 2 = 181), the safe choice focused first, destructive text red. Reader = title, facts line,
   tagline (italic, when Silo has one, as Android TV shows it), full synopsis, Close. Menus and pickers ("…",
   audio, subtitles, quality): a panel 128u wide, right-anchored on the content edge, as tall as its rows, bottom level with the button
   that opened it; capped so it never rises past the safe top from there (owner 12-02: long lists must not take
   the screen), showing whole rows plus a faded half row as the more-above/below hint; the header shows the count;
   focus scrolls the list row by row (render v18-long-list), rows 24u in two lines, the choice on top (body) and its details below (caption, tertiary colour, never cut off unless longer than the row; owner 12-03, option C) or one line 20u when a row has no details, with › or ✓ on the right; a focused row's corner radius is half its height, like every pill, drill-in with a "‹ Title" header, 40% scrim.
   The card menu (Menu on a card) is the same panel, anchored to the focused card instead of a button: its left
   edge one M gap right of the card (or its right edge one M gap left of the card when that side has no room inside
   the content edges), its top level with the card's top, moved up only as far as needed to end on the safe bottom,
   and capped like any menu. Reader facts use the hero's metadata formatter; parts the card lacks (e.g. season
   count) come from the item detail when the reader loaded it (owner 12-03).

**Replaces when accepted:** title at y = 68 (bar-derived), text on the safe line while cards sit at 58, focus
zoom with per-rail breathing, hand-picked card counts, TMDB pill (→ ★), VERSION/AUDIO/SUBTITLES strip (→ one
plain details line + "…" menu).

## B.4 Build plan

1. `LayoutTokens` in Bale.Core: platform inputs → every token and derived value above, with tests that match the
   generator's numbers for Xbox, tvOS and Roku. No visible change.
2. Home and Detail built behind layout v2 (`1d71e28a`), including library landings and movie/series Detail.
   Console comparison is pending. Grids, Calendar, Person, Settings and overlays follow in later previews.
3. A build check fails on literal layout sizes in XAML once every page reads `LayoutTokens`.

## 3. Information architecture (TV) (draft)

- **Top bar** (ShellPage): Home, library-type tabs, Calendar, Search, For You, profile menu. Order and dropdown
  behaviour follow tvOS `TVTopMenuBar.swift`.
- **Root pages**: Home, each library tab (Browse, Collections, …), Calendar, Search, Watchlist and Favorites.
- **Pushed pages**: Detail (movie, series), Person, History, Section catalog, Collection detail, Request Detail,
  Settings.
- **Overlays**: the player, dialogs, pickers, popovers, top-bar menus.

To fill in: the full map of what opens what, and which pages keep the top bar.

## 4. Page frames (draft)

For each frame: top inset, sides, what scrolls, where the first focus lands, and what Back does.

| Frame | Pages | Top | Sides | Notes |
|---|---|---|---|---|
| Landing | Home, library Browse | marquee, 0 offset (D2) | 48 | marquee mirrors focus |
| Under the bar | Calendar, Watchlist, Favorites, Collections | `SkylineTopBarClearance` 94 | 48 | |
| Detail | movie and series Detail, Request Detail | hero | 48 | first screen pinned; the focused section is centred (D7) |
| Pushed catalog | History, Section catalog, Collection detail | title | 48 (D4) | |
| Full screen | Search (D5, follow-up pending) | | 48 | no top bar, like Detail |
| Settings | Settings, Accounts | | 48 | rail and content |

## 5. Components (draft)

One subsection per shared component: purpose, where it is used, sizes (tokens), states (rest, focus, pressed,
disabled, loading, empty) and focus rules.

- **MediaCard** (`Themes/MediaCards.xaml`): the variants (poster, Home thumb, grid, Detail poster, episode, trailer,
  cast circle), caption gaps 11 / 7 / 8, one focus treatment (scale 1.05, glow, caption brightens), caption
  alignment per family (D3).
  Loading state (owner 12-03): before its image arrives a card is its final shape and size, from the row's card
  shape (wide rows wide, poster rows poster), at its corner radius, filled flat with the panel surface (#1C1E23);
  rows keep their final height from the first frame, and nothing changes size or position when the image arrives.
  Never a placeholder of another shape, never a row built as posters and re-laid as wide cards.
  Caption scroll (owner 12-03, as tvOS): a caption cut off with "…" stays cut off on every card except the focused
  one, whose title scrolls left inside the caption box: starts 1 s after focus settles, 30 epx/s, rests 1 s at the
  end, then starts again from the beginning after a 16 epx gap (one copy follows the other), and returns to "…" the
  moment focus leaves. The caption box keeps its size; both ends fade over 4 epx while it scrolls. A title that fits
  never moves. (Not the hero "marquee" of §4.)
- **MediaRail** (`Controls/MediaRail.xaml`): the header variants (Section 18, Request 15 + eyebrow), gaps, bleed,
  scroll pinning (index 0 → offset 0).
- **MediaGrid** (`Services/MediaGrid*.cs`): the presets (grid posters, catalog, Watchlist / Favorites 8 dense,
  Search), 20 / 30 gaps.
- **Section header and eyebrow**: sans 18, request 15, mono eyebrow (D9).
- **Marquee**: Home full-bleed and library compact.
- **Top-bar menu** (settled, console-checked 0.2.878): tvOS dropdowns, no scrim, 120 ms fade and scale both ways,
  mono spaced uppercase header, leading icons; library menus show the library column and the section flyout at once
  (flyout follows after 150 ms rest, Right enters it); For You order Watchlist, Favorites, Recommendations; Up at
  the first row and Back return to the tab; Down past the last row goes to the page content.
- **SkylineModalDialog, SettingsPickerSheet, SettingsValueRow, DetailActionPopover, EmptyStateView.**
- **Player chrome**: controls, Options panel, Next Up (`docs/player-controls.md`).

## 6. Focus and input (settled 12-02; not built)

Goal: one shared set of D-pad and Back rules instead of each page hand-rolling them. Every page declares a
**focus map**; one shared **focus router** applies the rules. Rules live in Bale.Core and are unit-tested, so CI
checks them instead of the console finding them. Sources: docs/ui/focus-building-blocks.md, owner rules in
memory (vertical never horizontal, Calendar focus, player map), tvOS `silo-apple/docs/tvos-focus.md`, upstream
guide §7.

### 6.1 Concepts

- **Zone:** a band of the page that takes focus as one unit: top bar, info box actions, season tabs, a rail, a
  grid, a pill row, a dialog. Zones are stacked vertically in page order (the page model, §2.1c).
- **Entry rule:** where focus lands when a zone is entered: `remembered` (last focused item in this zone, for
  rails and grids), `selected` (the selected tab, pill, day or season), `first`, or a named item (Play).
- **Edges:** what each zone does at its four edges: `stop` (nothing happens), `next zone` (Up/Down move to the
  zone above/below), or a named exception (the A–Z rail in Library Browse).
- **Memory:** each zone remembers its last item for the life of the page; the page remembers its focused zone,
  so Back to the page restores both (today's `IRestoresFocus` + `FocusRetry`, d7cb2f76 slot restore).
- **Overlay layer:** dialogs, pickers, popovers and top-bar menus sit above the page; while one is open it is the
  only zone that can take focus.

### 6.2 Shared rules (the router enforces them; pages can't override except where named)

1. **Vertical never horizontal.** Up/Down move between zones or between grid rows in the same column; at the
   first/last zone or row they stop. They never move focus sideways.
2. **Horizontal stays in the zone.** Left/Right move within a zone and stop at its ends; they never jump to
   another zone (exception: Library Browse's last grid column → A–Z rail, and back).
3. **Entering a zone uses its entry rule,** never geometric nearest-item: rails and grids → remembered card
   (first if none); tabs, pills, days, seasons → the selected one; Detail actions → last action, else Play
   (`DetailHeroFocus`).
4. **No traps.** Every zone has a way out by D-pad or Back; a zone with no focusable items is skipped.
5. **Focus never moves without input,** except when the focused item disappears (it then moves to its neighbour,
   tvOS rule) or a page/overlay opens.
6. **Back order:** close the topmost overlay → if focus is in the top bar or a dropdown, return focus to the page
   content → leave the page (pop) → on a root page, go to Home → on Home, leave the app. Back never acts twice
   on one press. The picker opened by Switch Profile returns to the previous profile (ad0065e8).
7. **Return restores exactly:** coming back to a page restores the focused zone, item and its rail/grid offset
   (whole-slot rules, §2.1), with the focus visual shown.
8. **Scrolling follows focus, not the other way round:** pages scroll only to keep the focused zone in its
   anchored position (heading line, §2.1c); rails scroll in whole slots; bumpers, triggers and Page Up/Down
   never page a scroller (player excepted, §6.4).
9. **Top bar:** reachable with Up from the first zone on landing pages; Down from a tab returns to the page's
   remembered zone; dwell opens the library/For You menus (250 ms), Down enters them, Back closes them.

### 6.3 Page maps (zones top to bottom; entry rule; exceptions)

| Page | Zones | Notes |
|---|---|---|
| Home / library landing | top bar → rows (each a rail; remembered) | Up from the first row → top bar. Entry: the first card of the first row, whatever its shape (Continue Watching when present; owner 12-03). Until the viewer's first key press, a row that arrives above the focused one takes entry focus |
| Detail (movie) | synopsis (when it has text) → actions (last/Play) → first row → further rows | no top bar on Detail; Back pops |
| Detail (series/episode) | synopsis (when it has text) → actions → season tabs (selected season) → episodes (remembered, else next-up) → further rows | first screen pinned (design-review #4) |
| Calendar | top bar → filter pills (selected) → week strip (selected day) → day rows (remembered) | owner deviation (memory: Calendar focus) |
| Library Browse | top bar → toolbar (Sort/Filter) → grid (remembered) ↔ A–Z rail | named exception, rule 2 |
| Other grids (History, Watchlist, Favorites, Collections, Section, Person) | header controls → grid | |
| Search | field → filter → People rail → results grid | full-screen follow-up pending (D5) |
| Settings | category rail (selected) ↔ content rows | Left/Right between rail and content |
| Dialogs / pickers / popovers | overlay zone; default = safe action (Cancel) | Back closes |
| Player | §6.4 | |

### 6.4 Player (owner map; unchanged, recorded here)

D-pad on clean playback reveals the controls, further presses move between buttons; A pauses (and shows
controls) / resumes; triggers tap = 10 s back / 30 s forward on release, hold > ~250 ms = steady rewind/fast-forward;
bumpers = chapters; controls auto-hide; media-remote keys keep the official mapping. The player keeps its own
input handler; the router only provides the Back order and overlay rules (Options panel, menus).

### 6.5 What changes in code (proposal, not started)

- Bale.Core: `FocusMap` (zones, entry rules, edges, exceptions) + `FocusRouter` (pure: given map, current zone/item
  and a key, returns the target or "stop"/"back"), with tests for every rule above and every page map.
- Bale.Xbox: one adapter that connects a page's XAML zones (Rail, MediaGrid, pill rows, overlays) to the map and
  handles keys app-wide; pages declare their map instead of handling keys. Migrate page by page behind a debug
  switch, starting with Home and Detail, then Calendar, grids, Settings, Search; the player last (Back/overlays only).
- Done = no page handles arrow keys itself except the player and the named exceptions.

### 6.6 Owner answers (12-02)

- Back from Movies/Series/For You/Calendar goes to Home: yes (keep).
- Left from the first card of a rail: stop (keep).
- Grid Down past the last row stops, also when the last row is partial: yes.
- Up from Detail's actions does nothing (no bar on Detail): yes. **Amended 12-02 (twice):** Up from the actions goes
  to the synopsis whenever it has text, cut off or not (owner: "it feels odd that some can open while others can't");
  A opens the full synopsis in a reader (SkylineModalDialog), Back closes it and returns to the synopsis; Down returns
  to the remembered action. Empty synopsis: Up stops. Reverses D8 for Detail (tvOS dropped its reader as a side fix
  in silo-apple 89c015ca; Android TV keeps it).

Status: Home + Detail built (cbb32c56) behind `focus-router on|off`, console-checked 0.2.896 (D-pad rules pass; Back-to-exit on Home needs a real controller; overlays/menus not checked). Next: Calendar, grids, Settings, Search; then make it the default.

### 6.7 Focus memory (owner 12-03; design, not built)

Why: rule 7 (return restores exactly) has been fixed about 25 times since 11-01. Every fix read the position back
from the screen at the moment the page left: which card had focus and the ScrollViewer's offset. That offset moves
on its own (the virtualizing panel re-estimates its extent), and leaving Home tears rows down, so a late read saves
card 0 (console 0.2.920: `capture ... panel=0`). Repairs (drift repair, slot hold, held settle) then fought the
symptoms. The fix is to stop reading position from the screen.

1. **One store, in Bale.Core.** `FocusMemory` holds, per page entry on the back stack: the focused zone, and per
   zone the remembered item. UWP-free and unit-tested like `FocusRouter`.
2. **Written as focus moves, never on leave.** The router writes the store on every focus change it makes or
   sees. Leaving a page reads nothing from the UI and captures nothing, so it can never be too late.
3. **Keys are identities, not positions.** Zone = the row's Silo id (`MediaRow.Id`), never its index on the page.
   Item = the card's Silo content id (`MediaCard.ContentId`, the same id as the `/item/…` route, e.g.
   `movie-imdb-tt…`; an episode card keeps the episode's id). The pair (row id, content id) is the key, since one
   title can sit in several rows. Two hints are kept only as a fallback for a title that is gone: its index in the
   row and its on-screen slot (0 … visible − 1).
4. **Position is computed, never saved.** On return, for each remembered rail: find the item by id (else the
   index hint, clamped: the neighbour rule, §6.2 rule 5); offset = (index − slot) × pitch, clamped to the row's
   whole-slot range (§2.3). The focused zone goes on its anchor line (first-row line, §2.3 rule 3). The page lays out at
   those offsets before its first frame, then focuses the item with its focus visual (§6.2 rule 7). No
   ScrollViewer offset is stored, so nothing can drift.
5. **Data that changed while away:** the item moved in its row → follow the id, keep its slot where the row allows
   (Continue Watching moving the watched title to the front works). Item gone → its neighbour at the old index.
   Row gone → the nearest row below, else above. New rows above → the remembered row still keeps the anchor line.
6. **Lifetime:** as today (a page entry's memory lives while the entry is on the back stack; Home's survives tab
   switches and playback). Ids and small numbers only, no UI objects: a few KiB at most.
7. **Debug:** `bale-debug.sh focus-memory` prints the store (page entries, zones, item ids, hints), so a wrong
   return shows what was remembered, not what the screen looked like.
8. **What goes away:** departure capture, drift repair, slot hold and per-page restore code (`IRestoresFocus`,
   `FocusRetry` loops, RailSlotHold/RailSlotPlace) as each page moves to the store; layout v1's restore code goes
   with layout v1.
9. **Tests (CI, no console):** sequences such as focus card 2 of row 1 → open Detail → row 1 reorders → Back;
   item removed; row removed; rows added above; Back twice; a tab switch and return; playback and return.

10. **Rows and grids own their geometry (any platform).** A card's position is computed (index × pitch on the slot
   grid, §2.3), never measured from or estimated by a list control. A row keeps a fixed pool of card views (the
   visible slots plus the ones the edge fade shows, §2.3 rule 4) and reuses them as it scrolls; the item to focus is
   always built before focus moves to it; the row's scroll position is set and animated by the app, so nothing
   moves without input (§6.2 rule 5). The row's full extent is count × pitch, known exactly, never estimated.
   How a platform builds this is its own choice (porting notes, §2.6): the rule is only that no layout number is read
   back from the toolkit.
   Bale (owner 12-03): the rail model is Rust, in `native/bale-core` behind its C ABI: slot math, extent, the
   offset for a remembered card, which indexes are visible/faded/prefetched, focus moves (neighbour, edge stops,
   Explore all), and the focus-memory store of this section. The XAML side is a thin rail control: it asks the model
   for positions and the offset, places its pooled card views there, animates the offset, and reports input and
   focus. It reads no size back from XAML. It replaces the stock ListView in Home rows and deletes the wrappers built
   around it (measured panel swap, extent waits, drift repair, slot-offset retries). This is the first step of moving
   Bale.Core's logic to Rust; the XAML layer stays until a Rust UI (FerroUI) is proven on the console.

Order: after the current return-focus fix lands. Build the store and Home first behind `focus-router`, then Detail,
then the other pages of §6.3, each one deleting its old restore code.

## 7. Motion (draft)

Focus 120 ms, marquee debounce 150 ms, menu dwell 250 ms, menu open fade ~120 ms. Check each against tvOS.

## 8. State and memory (draft)

What persists (per profile, per session, in memory), what rebuilds after playback, and the Home rebuild on return
(deviation).

**Decoded artwork in menus** (owner 12-03; follows the 11-30 rule "playback memory first, menu memory less critical"):
1. Menus may keep decoded card art in RAM for pages the viewer can go Back to (Home first, then library grids and
   Detail rails), at display size, least recently shown dropped first.
2. The cap scales with the device: 5 % of the app's memory limit read at runtime (`MemoryManager.AppMemoryUsageLimit`;
   Series X measured 3328 MiB → 166 MiB), and an insert never takes the app's usage above the limit − 1 GiB. When the
   system reports memory pressure (usage level High, or the limit drops) the cache halves; at Overlimit it empties.
   A software copy and a GPU copy both count. No fixed MiB number in code.
3. Playback entry empties it before the player starts (the encoded bytes stay in the 512 MiB disk cache); nothing is
   added while a playback session is open.
4. Leaving playback: the page shown next is rebuilt from the row data already in memory (no network refetch), and the
   cards its focus memory says were on screen (§6.7) are decoded from disk before the page appears, then the rest
   of the viewport, then the cache refills as pages are shown.
5. Full: the least recently *shown* image is dropped first (a card counts as shown again every time it is on screen),
   never an image on screen now.
6. Load order (owner 12-03), highest first: (1) the focused card, then the rest of its row's visible cards; (2) the
   other visible rows' cards, top to bottom; (3) each visible row's faded edge cards and one slot ahead; (4) prefetch:
   the first viewport of the row below, then two more slots ahead in the focused row, then the row above. Nothing
   deeper; the rest loads as it comes into view. Disk cache first, network only for art never fetched.
7. Prefetch follows focus: it is planned again from each settled focus position (150 ms with no move, the hero's
   debounce), skips art already in RAM, cancels queued loads for an old position (a decode already running finishes
   into the cache), only fills spare allowance (never evicts on-screen art; if everything held is on screen it
   waits) and never runs during playback. Steps 1–3 run at once, without the debounce.
8. Debug: `bale-debug.sh image-cache` shows entries, bytes, the cap and the limit it came from, plus prefetch
   queued / done / cancelled counts.

## 9. Owner's design concerns (open list)

Add each concern as the owner raises it. Once it is decided, move the result into the right section above and
mark it here.

| # | Date | Screen | Concern | Decision | Moved to |
|---|---|---|---|---|---|
| 1 | 12-01 | All | Small text: tvOS sizes vs Microsoft's minimum (D10) | tvOS sizes | §2 |
| 2 | 12-01 | Home vs Detail | Title case differs between screens (upstream inconsistency) | open | |
| 3 | 12-01 | Settings | "Ghost" focus marker left on General when moving to a profile | open: check tvOS | |
| 4 | 12-01 | Top-bar library menu | Section column's top edge sits lower than the library column's | open: tvOS aligns the first section row with the focused library row (`TVCascadeSelector.swift:156-213`), not the panel tops | Match tvOS for now (owner 12-01); may revisit (option: same padding and header size in both panels so tops and first rows line up) | §5 Top-bar menu |
| 5 | 12-01 | Sign Out dialog | Third button truncated "Sign Out & Remove Se…" at tvOS's 130 epx buttons (the three-button form looks Android-TV-derived; check tvOS) | open | |
| 6 | 12-01 | Sign-in (password) | Right-hand "Use your phone" panel is a tall mostly empty box | open: compare tvOS | |
| 7 | 12-01 | Profile picker via Switch Profile | Back quits the app; tvOS reopens the previous profile on the page it was on | Fixed ad0065e8, console-checked 0.2.880 (Settings card, profile menu) | §6 |
| 8 | 12-01 | All rails (Calendar first) | Safe zone is a boundary for critical info; rails should rest on a fixed, symmetric slot grid and scroll in whole slots. Measured 0.2.880 Calendar (130 epx cards, 20 gap): start = cards 48..928 epx (6th 16 epx past the right line); focus on card 6 jumps to the end; end = 12..892 (first 36 epx past the left line, last 68 from the edge). 6 cards = 880 epx > 864 epx between the 48 lines (tvOS fits at its 40 inset) | Done c624644c, console-checked 0.2.881; other rails next (screenshots first) | §1, §2.1 |
| 9 | 12-01 | Detail (owner reference screenshots, demo title) | Top area is an empty void: no wordmark, top bar or avatar; moving content up would be awkward. tvOS has the same (no bar, hero top 116 pt = 58 epx, `TVDetailHero.swift:14`) | Owner 12-02: no bar after all (dimmed-bar preview dropped; art-forward rejected). Instead: info block moves up to the top safe line; cast as cards (8×88 slots, photo + name + role); first screen shows one full card row (movie: cast; series: season tabs + 4×196 episodes); all Detail rails on the slot grid. Rule (owner 12-02, fewer moving parts): Detail = landing shifted up by one constant (bar height); info block layout identical to the landing marquee; opening Detail slides the old page up by that shift while Detail fades in; no disabled bar kept in Detail. Info block = shared parts: TitleBlock (same on both pages), VideoDetailsStrip (badges on landing ↔ VERSION/AUDIO/SUBTITLES readout on Detail; only this swaps), Detail-only ActionsRow; season row in a computed gap below the actions (no fixed-height synopsis gap). Preview `layout detail-layout=compact` in progress (Sol) | |
| 10 | 12-01 | Landing marquee vs Detail hero (owner reference screenshots) | Title block looks different per page: Detail synopsis runs wide into the art (tvOS hero content 1080 pt = 540 epx, 3 lines; marquee 880 / synopsis 780 pt = 440 / 390 epx, 2 lines); landing shows quality chips (480P, AAC STEREO) while Detail shows a VERSION / AUDIO / SUBTITLES text readout | open: one shared title-block component proposed 12-01 | |
| 11 | 12-01 | Detail rails | Cast, trailers, collections, related and episode rails still start on the 48 line and end off-grid (not on §2.1 yet); series episode Detail shows a tall empty gap between a short synopsis and the Starring line | open | |
| 12 | 12-02 | Search | When the results are scrolled, the People header and photo draw over the top bar (console 0.2.885) | open: bug | |
| 13 | 12-02 | History | "YOUR LIBRARY / Watch History" header sits lower than other pushed-page titles | open | |
| 14 | 12-02 | Detail cast rail (movie) | At rest the cast rail's role line falls below the bottom safe line (≈530 epx vs 513); a two-line name pushes it into the next line; two titles looked different only because one shot predated Stage 5 | open: fit names + roles inside 513 at rest (or show only names until focused) | |
| 15 | 12-02 | Parity process | D8 copied a tvOS removal (synopsis reader) that upstream made only as a side fix for touch-remote stray Up (silo-apple 89c015ca). Copying a reference without its reason imports platform trade-offs | open: owner to review the upstream parity check / flow into Bale (should the daily parity review record why a reference changed?). Interim rule: read the upstream commit before copying a removal | |
| 16 | 12-02 | Home and library cards | No way to read a title's full details without opening its page | Owner 12-02: add a "Details" entry to the card menu (Menu button) that opens the same synopsis reader as Detail (title, facts, tagline, full synopsis). A Y shortcut with an on-screen hint is a possible later step, not now | |
| … | | | | | |
