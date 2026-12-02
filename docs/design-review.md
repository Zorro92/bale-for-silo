# Design review (planned)

Status (2026-11-30): planned, to start after the debug-code review. Bale copies the official Silo TV apps by
default (AGENTS.md). The official apps are still in development, and the owner disagrees with some of their design
decisions, so this review collects those in one place, decides each one, and records every accepted change as a
deliberate deviation in AGENTS.md, as the existing ones are.

## How it runs

1. **Collect.** The owner lists what they'd change: screen, what bothers them, what they'd rather see. Screenshots
   help (`scripts/xbox-screenshot.sh`). Items go in the table below.
2. **Look up.** For each item, note what Android TV and tvOS do (file and line), whether the official apps differ from
   each other, and what Microsoft's Xbox guidance says.
3. **Decide.** Per item: keep official, change, or report upstream (and keep official until upstream answers). Note
   the cost: how many screens and shared styles it touches.
4. **Mock up** the bigger ones before building: a console screenshot with the change, or a side-by-side.
5. **Build in batches** grouped by shared style (margins first, since they touch every screen), each verified on the
   console with before/after screenshots, then recorded in AGENTS.md and `docs/parity-backlog.md`.

## Items

| # | Screen | Concern | Official does | Proposal | Decision |
|---|---|---|---|---|---|
| 1 | All | Previous side insets varied by screen, with several closer to the screen edge than Xbox’s 48 epx title-safe line | Apple TV screenshots show 40 epx for Home rows, 50 for Detail, 80 for player controls and 8 for the library grid | Use 48 epx throughout, preserve right-edge bleed where intentional, and keep landing offset at 0 | Owner approved 2026-12-01. Implemented. Console check pending. |
| 2 | Search, Calendar | Search box, filters, results and people portraits and Calendar filters, day controls and shelves used 40 epx | Android TV `Spacing.safeArea` is 40 dp | Align with item 1 | Owner approved 2026-12-01. Both now use 48 epx. Console check pending. |
| 3 | Search results | The sixth column runs past the right safe line, almost to the screen edge (`SearchPage.xaml` `Results` right padding 8) | tvOS `SearchView.swift:59–64,345–350` gives both sides the same 110 pt safe padding around a centred column of at most 1600 pt; `TVCatalogGrid.swift:50–61` shows up to six columns of fixed 220 pt cards, as many as fit. Android `TvSearchScreen.kt:659–666` uses adaptive cells (132 dp minimum, 14 dp apart, each card filling its cell: `TvCatalogGrid.kt:231,330`) between 40 dp start and 24 dp end padding: six 137.7 dp columns (`TvArtworkLayout.kt:35–36`, 138 dp, "the widest catalog grid cell"). Both show six columns at 1080p. | Match the left inset already used by this page; keep the app-wide margin decision separate | Six columns confirmed on 0.2.853 at 40 epx sides. Superseded by D5 (owner 2026-12-01: match tvOS) in Stage 4 (ui-structure-audit.md): tvOS's 110 × 165 epx cards with 20 / 30 epx gaps on the shared MediaGrid. Inside the 48 epx sides tvOS's fitting rule gives six columns; each card is centred in its 127 epx column, so the first art starts at 56.5 epx and, with 2 epx of whole-slot spare, the sixth ends 58.5 epx from the right. Results padding is 48 left and 28 right, and the final container adds 20 epx. The People section cancels the grid padding and the portraits have their own 48 epx insets. The full-screen layout is a follow-up. Xbox check pending. |
| 4 | Series Detail | With an episode card focused, its title and air date sit in the bottom 27 epx | Both apps pin the series page's first screen at the hero, so moves between the hero, season tabs and episodes never scroll (tvOS `TVSeriesDetailView.swift:42–72,974–1001`; Android's fixed first viewport, `TvItemDetailScreen.kt:1259–1293`). tvOS sizes the hero so the first rail (still, both caption lines and 12 pt vertical padding: `TVEpisodeRail.swift:424–428`) ends just above the safe area (`TVDetailHero.swift:12–14`). Where the caption would run past that first screen, the series hero gives up top inset and the rest moves up with it: tvOS `seriesHeroLift` (`TVDetailHero.swift:20–25`, applied at `TVSeriesDetailView.swift:441–442`), Android `seriesLift` (`TvDetailHero.kt:99–106,165,559–560`; `compactSeries = isSeriesDetail` at `TvItemDetailScreen.kt:1088`): 16 epx, only at the Large card size. At the default size the caption ends in the bottom 27 epx, as in Bale. Supporting sections: Android anchors their top 18 % down on entry (`TvItemDetailScreen.kt:3261–3306`); tvOS centres complete poster-rail sections (`TVDetailFocusScroll.swift:76–82`). | Reveal the complete focused rail above Xbox's bottom 27 epx | implemented 2026-12-01; console check pending. The official series lift, sized for Xbox's bottom title-safe line instead of the screen edge: a series page's hero top inset is 33 epx, not 58 (`SkylineDetailSeriesHeroInset`, set by the `SeriesBody` state). By the XAML's sizes the air date, the caption's last line, now ends at 506.7 epx (531.7 before) and the rail with its 6 epx bottom inset at 512.7; the hero's top stays 6 epx below the top line. The first screen stays pinned: nothing scrolls on episode entry, the page never moves between the hero, season tabs and episodes, and Rail/RailScrollState and the Detail return entries are unchanged. Cast, Collections, Trailers, More Like This and Details keep the 18 % entry anchor and move up only when a section that fits the title-safe band would cross 513 epx (`DetailFocusScroll`); a taller one keeps its heading at the anchor. Follows tvOS and Android, which share the mechanism; the 25 epx lift at Bale's only card size goes into AGENTS.md as a deviation once the console confirms it. |
| 5 | Settings | The version text at the bottom of the rail is just below the bottom safe line (non-critical text) | tvOS `TVSettingsView.swift:175–177,201–208` adds 24 pt below the rail inside its outer safe padding. Android `TvSettingsScreen.kt:517–522,676–681` has 40 dp outer bottom padding and no additional rail-bottom inset. | Lift it with the rail's bottom inset | implemented 2026-12-01; console check pending. tvOS's 24 pt as a 12 epx rail bottom padding (`SkylineSettingsRailStyle`) lifts Sign Out and the version together; the 40 epx outer bottom padding stays. By the XAML's sizes the version's line box now ends at 488 epx; it ended at 500 before, already above 513, so the console check should confirm what the overlay showed. Follows tvOS where the apps differ. |
| … | | Owner's concerns to add | | | |

Title-safe findings come from the 2026-11-30 pass on 0.2.838 (screenshots with a 5 % overlay, 96 × 54 px at 1080p).
Already inside the safe area: the player's controls and Options panel, Detail's hero, Settings' content, the
profile menu and Who's Watching.

Items 3–5 were checked against the local official sources at silo-apple `b4da090b` and silo-android `cb588a39f`. The
layout guards (`SearchLayoutTests`, `DetailSeriesLayoutTests`, `DetailFocusScrollTests`, `SettingsChromeTests`) cover
the constants, the layout arithmetic and the scroll targets; they do not render UWP. Console validation must check:
Search, six columns with the first poster starting 48 epx (96 px at 1080p) from the left and the sixth at rest
ending 50 epx (100 px) from the right, with its focus lift and glow unclipped; series Detail, the episode title and air-date
lines above y = 513 epx (1026 px) with the hero still below y = 27 epx (54 px), and no page movement between the
season tabs and the episodes, also after Back from the player; supporting rail captions on entry and return; and the
Settings version above y = 513 epx.

Console check (0.2.853, 2026-12-01, screenshots with the 5 % overlay): Search shows six columns with the sixth poster ending 40 epx from the right edge, matching the left; series Detail with an episode focused has its title and air date at about 1002 px, above the 1026 px line, hero top inside; Settings' version text at about 960 px. This confirmed items 3–5 at the previous side margins.

## tvOS comparison

The maintainer recommends the tvOS app as the UI reference (2026-11-30). A first, unverified comparison is in [tvos-ui-comparison.md](tvos-ui-comparison.md); the repo's App Store screenshots (silo-apple `project-images/app-store/apple-tv/`, 2026-11-25) show Home, both Detail pages and Who's Watching and look close to Bale. Screenshots of the top-bar menus, the player, its playback menu, Next Up and the A–Z rail are to be asked of the maintainer.

## Apple TV screenshots (2026-12-01)

Six real 1920×1080 screenshots from an Apple TV (kept outside the repo: they show a personal library): series
Detail with an episode focused, a Movies library grid, the Next Up page, the player Info panel, the player
controls, and Home with the For You menu open. Measured (px at 1080p; epx = px / 2):

- Side edges differ per screen: Home rows 80 px (40 epx); Detail 100 px (50); player controls 160 px (80);
  Next Up page 180 px (90); the library grid and its Sort / Filter / Shuffle toolbar start at 16 px (8 epx), and
  the A–Z rail touches the right edge. tvOS has no single margin, and its grid ignores the TV safe area.
- Home's "Continue Watching" header sits at 604–635 px; Bale's at about 630–655 px. tvOS rows are not lower than
  Bale's, so the 28 epx landing offset read from the code doesn't show as rows sitting lower on screen.
- Series Detail: the focused episode's air date ends at 1044 px, below the 1026 px title-safe line (Bale now keeps
  it above, design-review #4).
- Confirmed from the screenshots: unfocused card captions dimmed and the focused one bright; Home metadata with
  "40m left"; the For You menu opens with no page darkening, a spaced uppercase "FOR YOU" header and icons, in the
  order Watchlist, Favorites, Recommendations; a rating (star) button on Detail; the player's right-hand buttons
  are Next Up, Playback Menu and Close, with coloured intro and credits bands on the progress bar; the Next Up page
  shows the video shrunk at the left, Play Next Up with a countdown, Keep Watching, Exit Playback, "Auto-play is
  On" and an On Deck row; the player's Info panel has Info / Stats / Video / Audio / Subtitles tabs.

The owner chose a consistent 48 epx Xbox title-safe side inset and 0 epx landing offset on 2026-12-01.
The common side edge preserves title-safe alignment and the landing layout keeps the next row heading in view.
The player’s controls and Options panel also align to the 27 epx vertical title-safe line (previously 26).
For before/after captures, the debug `layout margin=tvos` setting restores the previous Bale side values on
next launch. Use `layout margin=48` for the new default or `layout reset` to reset both comparisons.

### Library and For You dropdowns

- The menus float over the page with their own shadow. Both directions use a 120 ms ease-out fade and
  scale between 0.96 and 1 around the tab anchor. The Xbox animations setting can suppress the motion.
  See `TVMainTabView.swift:744-748,805-824,870-882` and `SiloTheme.swift:242-247`.
- The headers use an uppercase mono face, 0.26 em tracking and 38% white (D9) at 7 epx (D10, matching
  tvOS's 14 pt `TVSkylinePanelHeader`). The panels clamp to Xbox's 48 epx
  side inset and omit the controller hint footers. See `TVTopMenuBar.swift:978-994,1220-1241`,
  `TVCascadeSelector.swift:217-230,369-384` and `SiloTheme.swift:227-234,270`.
- Level 1 shows an Xbox equivalent of the tvOS film, television, music note, book or mixed library stack
  symbol. With multiple libraries, level 2 is visible from preview on the current library. It aligns its
  first section to the anchored row and follows focus after 150 ms. Right enters the focused library's
  sections immediately and Left returns to its library row. Up from the first row closes to the tab.
  Down past the last row closes to the page's normal focus target. Bale still filters Collections by
  availability. See `TVTopMenuBar.swift:109-118`, `TVCascadeSelector.swift:141-181,203-212,255-265,431-447,467-526`
  and `SiloTheme.swift:272-274`.
- For You shows Watchlist, Favorites, Recommendations with a filled bookmark, filled heart and sparkles.
  Down enters on Watchlist. See `TVTopMenuBar.swift:1190-1201,1220-1257`.

#### Xbox console checks

- [ ] Launch to Home. Dwell on For You and on a library tab. Capture the menu and confirm the page stays
  at the same brightness, the header and icons read at rest and on focus, and the menu fits the 48 epx sides.
- [ ] Sweep across tabs before the dwell, then switch tabs with a preview open. Open, close, and reopen
  quickly with Down and Back. Both menus should fade and scale without a flash or a stale focus target.
- [ ] In For You, verify the three rows and select each with A. Verify Up on Watchlist and Back return to
  For You, and Down from Recommendations closes to the visible page's content.
- [ ] In a multi-library tab, confirm both columns appear before Right. Move Up/Down quickly in level 1
  and verify the flyout follows on rest. Press Right before the follow finishes, select a section with A,
  and confirm it belongs to the newly focused library. Check Left, Up at the first row and Down at the last
  row in both columns. Try a scrolled library list with a saved scope below the first visible rows.
- [ ] In a single-library tab, confirm only the section column appears and its vertical exits work.
  Return from Detail to a scrolled Home rail and check that the remembered card and offsets restore.
  Play and leave an item to check the normal return path.

Console check (0.2.878, 2026-12-01): passed, no crash. For You opens with no page darkening, the spaced
"FOR YOU" header, icons, Watchlist, Favorites, Recommendations; each row opens its page with A; Up on Watchlist and
Back return to For You; Down from Recommendations goes to the page's content. Movies (two libraries) shows both
columns at once; Right then A picks a section of the newly focused library; Up at the first library returns to the
tab, Down at the last leaves to the content; Down reopens on the saved library. Home after Detail and after a short
playback restores the scrolled rail's fourth card. Not checked: a single-library tab (none on the test server) and a
scrolled library list.

## UI structure (modular layout)

[ui-structure-audit.md](ui-structure-audit.md) (2026-12-01, judged against tvOS) inventories every rail, grid, header, page frame and dialog, proposes shared components and tvOS layout tokens in 7 stages, and lists owner decisions 1–12. The row-by-row check of the Gemini comparison is [tvos-ui-comparison-verified.md](tvos-ui-comparison-verified.md).

## Detail top band (owner 2026-12-01)

On movie Detail, series Detail and Request Detail, the top band above the hero title (58 epx on movie/request, 37 epx on series) sits over a full-screen page with no top bar; the default `614 × 378` top-right `ArtBox` with its linear left fade leaves the top-left as a dark slab.

- **Debug preview switch (default unchanged):**
  - `scripts/bale-debug.sh layout detail-scrim=art` (applied on next launch): expands `SkylineDetailArtBoxStyle` to `960 × 540` and switches `MaskedArt` (`detail: true`) to an R2-dithered elliptical mask (`GradientBitmap.Mode.RadialMask`, `bale_ui_gradient_render` mode 3) anchored behind the hero text block, multiplied by the existing bottom fade into the rails.
  - `scripts/bale-debug.sh layout detail-scrim=default` or `scripts/bale-debug.sh layout reset` restores the default on next launch.
  - Person page and the Requests hub marquee are unaffected.
- **What to compare on console screenshots:**
  - Bright-sky and dark backdrops on movie Detail, series Detail and Request Detail: artwork visible edge-to-edge across the top band and upper right without a hard oval edge or 8-bit banding.
  - Text legibility behind every hero line (2-line title/logo, metadata, 3-line synopsis, credit line, `VERSION` / `AUDIO` / `SUBTITLES`, action buttons) and solid tinted `Wash` behind rail headers.

## Detail first screen (owner 2026-12-02)

Use `scripts/bale-debug.sh layout detail-layout=compact` and relaunch. `detail-layout=default` or
`layout reset` restores the previous geometry on next launch. Detail has the full screen with the shell bar
in its usual home on the landing pages. Episode routes that resolve to their parent series use the series
layout and retain the route's episode selection.

The compact layout uses a 2 epx spacing unit and a two-unit margin inside the Xbox title-safe band
of y=27..513. That puts the Detail title at y=31 and the padded, focused end of the first card row at
y=509. The landing bar's top and height plus one unit determine the 62 epx transition shift, so the
landing title starts at y=93. The 240 ms Composition crossfade still moves the whole departing landing
Shell, including its bar and rails, and reverses the movement on Back.

Landing and Detail use the same `TitleBlock`. The logo and fallback title share a 440 × 79 epx slot
sized from two 39.5 epx title lines. A title with a subtitle uses one line each. The outlined rating
badge leads one metadata line, followed by year, runtime or season count, the TMDB mark (`RatingMark`:
the teal TMDB wordmark and pill, then the score), type, and up to two genres, with dimmed dots between
them two units apart (`TVDetailHero.factsRow`). The line never wraps: only its last token trims. A
standalone episode uses season and episode labels and up to one genre. A focused episode in series
Detail uses its air date and runtime with the parent rating. The landing card supplies the fields it
has, including the raw TMDB score when returned. Season count and the server's formatted rating list
come from Detail. Both pages show up to three synopsis lines at 390 epx width. Credit follows the
synopsis by one unit, or follows the metadata if the synopsis is empty. Both use the same
detail-derived director or starring credit. For an episode or season that opens a parent series, the
landing credit switches to the parent's credit when it arrives.

The title block reserves space for all three synopsis lines and one credit line. The previous minimum
height let XAML's natural editorial measurement extend the block and move the controls below it. In
compact mode the shared strip and Detail actions now start at fixed positions. Detail action messages
share the strip.

Every first screen follows one page model (owner 2026-12-02): the top region (the bar on a landing
page, shifted out on Detail), the info box top-anchored under it at a fixed maximum size, exactly one
complete row bottom-anchored at y=509 with its rail on the 58 epx slot frame, and one flexible gap
between them. On a series, the season tabs sit directly above the episode rail (their band one unit,
2 epx, above it) and the flexible gap lies between the actions and the tabs. The first screen stays
pinned between hero, tabs and episodes. An empty season shows its message alongside the tabs, and
the band then sits one unit above the first supporting row. Landing pages (Home, library landings and
For You Recommendations, whose rows move onto the slot frame too) end their first row on Detail's line.
The rows' viewport starts one unit under the info box (y=277), and the first row's lead gap tops the
row stack. Every row has the same space below it (`LandingRowGap`, 70 epx, or 67 with the text floor),
the smallest that keeps the next row's heading below the canvas and the row above under the info box
for every row kind. Square covers without a second caption line sit lowest. Up/Down, a quiet refresh
and Home's return pin each row the same way, so every scroll position shows one complete
bottom-anchored row.

| Hero element (resting y in epx) | Detail | Landing |
|---|---:|---:|
| Title or logo slot | 31–110 | 93–172 |
| Metadata | 112–127.5 | 174–189.5 |
| Synopsis, one to three lines | 129.5–144.5 / 174.5 | 191.5–206.5 / 236.5 |
| Credit, after one / three synopsis lines | 146.5–159 / 176.5–189 | 208.5–221 / 238.5–251 |
| Video details | 191–213 | 253–275 |
| Actions | 215–253 | — |
| Season band, above episodes (default / text floor) | 317–351 / 307–341 | — |
| Landing scroll viewport | — | 277–540 |

The row starts where its heading, art, two caption lines, focus clearance and rail padding end at
y=509. The art's focus outline fits within the heading gap and the card's caption space. Any
downward caption shift is reserved after the caption before counting the bottom padding. The
flexible gap before that row (or before the season band on series Detail) is the only gap that depends
on its kind. A gap below one unit fails the layout calculation. Collapsed sections contribute no
spacing.

| Detail first row | Flexible gap (leaf / series) | Season band y (series) | Resting art y | Last caption bottom | Bottom with focus and padding |
|---|---:|---:|---:|---:|---:|
| Cast, eight 88 × 88 photos | 89 / 53 | 306–340 | 374–462 | 503 | 509 |
| Trailers, four 196 × 109 stills | 73.5 / 37.5 | 290.5–324.5 | 358.5–467.5 | 503 | 509 |
| Posters, eight 88 × 132 covers | 48 / 12 | 265–299 | 333–465 | 503 | 509 |
| Episodes, four 196 × 109 stills | — / 64 | 317–351 | 359–468 | 503 | 509 |
| Trailers with text floor | 63.5 / 27.5 | 280.5–314.5 | 348.5–457.5 | 503 | 509 |
| Posters with text floor | 42.5 / 6.5 | 259.5–293.5 | 327.5–459.5 | 503 | 509 |
| Episodes with text floor | — / 54 | 307–341 | 349–458 | 503 | 509 |

A landing row keeps Browse's own header gap (10 epx) and 7 epx rail inset, so its last caption line
ends at y=502. A row whose cards have no second caption line (no year, as on collections) keeps the
2 epx line gap and sits lower by that line. Each cell below gives the value with two caption lines and
then with the title line only.

| Landing first row | Flexible gap | Row top y | Resting art y | Last caption bottom | Bottom with focus and padding |
|---|---:|---:|---:|---:|---:|
| Posters, eight 88 × 132 covers | 15 / 28 | 290 / 303 | 329–461 / 342–474 | 502 | 509 |
| Landscape, four 196 × 109 thumbs | 42 / 55 | 317 / 330 | 356–465 / 369–478 | 502 | 509 |
| Square, eight 88 × 88 covers | 59 / 72 | 334 / 347 | 373–461 / 386–474 | 502 | 509 |
| Posters with text floor | 9.5 / 25 | 284.5 / 300 | 323.5–455.5 / 339–471 | 502 | 509 |
| Landscape with text floor | 36.5 / 52 | 311.5 / 327 | 350.5–459.5 / 366–475 | 502 | 509 |
| Square with text floor | 53.5 / 69 | 328.5 / 344 | 367.5–455.5 / 383–471 | 502 | 509 |

Cast photos decode at 176 px wide on a 1080p canvas. Every full rail rests at x=58..902 epx and
section headings start at x=48 epx. Supporting sections retain their focus anchors. Returning
restores the saved whole-slot offset and the selected card.

### Console check list

- [ ] Enable compact and relaunch. Open movies with tall logos and two-line fallback titles. At Play
  focus, check cast, trailers and poster first rows including both captions above y=513. Look for truncation on long names
  and roles, missing photos, and focus lift on both ends.
- [ ] Open a series and an episode through its parent route. Verify a three-line synopsis, season tabs,
  four episodes with both captions, and the top and bottom focus rings. Move between all three regions
  and change seasons in both directions. The page should stay still. Compare empty, one-line and
  three-line synopses. The credit should follow the text while the strip and episode shelf stay fixed.
- [ ] Exercise a short row and a long row of each card family. Check the x=48 headers, x=58..902 resting
  grid, one-pitch scrolling, index-zero return, end alignment, and Back from a person, collection,
  similar title or trailer. Verify focus and the previous offset after returning.
- [ ] Open Detail from Home and a library landing, then go Back. Check the rise and reverse, Home's
  remembered card and rail offset, and title continuity with both logo and text marquee variants.
  Compare with Search, Calendar and Person entry, and Play then Back.
- [ ] On Home, a library landing and For You, check that the first row's focused card and both caption lines end
  where Detail's first row does, with no part of the next row's heading on screen. Press Down and Up through
  posters, Continue Watching and a row without years. Every row should settle bottom-anchored, with the row above
  hidden under the info box. Repeat after Home → Detail → Back, and confirm the reopened row, card and rail offset.
- [ ] On a series, check that the tabs sit directly on the episode rail, with the free space between the actions
  and the tabs and none below the episodes. For an empty season, the tabs should sit on the first supporting row.
- [ ] The metadata line on landing and Detail should show the outlined rating badge, the teal TMDB wordmark and pill
  before the score, and dimmed dots. A long genre list should trim only its last genre.
- [ ] Check `layout detail-layout=default` and `layout reset` on relaunch. In both modes, press Up
  from the hero and confirm focus stays in Detail.

## Related open decisions

- Text below Microsoft's minimum sizes (`docs/store-readiness.md`, "Decisions for the owner").
- Accessibility work, deferred (same file): high contrast and contrast over artwork fit naturally into this review.

## Official-app inconsistencies to raise with the Silo maintainer (owner, 2026-12-01)

Collected as we find them; a short note for the owner to send later.

- Title text case: Home's marquee shows a title without logo art as written; tvOS Detail upper-cases the same title
  (`TVDetailHero.swift:550`), so the same title reads differently on two screens.
- Side margins differ per screen on tvOS (library grid 8 epx, Home rows 40, Detail 50, player 80, Next Up 90).
- The library grid ignores the TV safe area (posters at the screen edge, A–Z rail touching the right edge).
- The focused episode's air date on series Detail runs into the bottom title-safe margin.
- Empty Watchlist copy "Tap the bookmark icon on any item to add it here" assumes touch, on a TV app.
- Android TV's leftover `tvPageStartPadding = 12.dp` puts History 12 dp from the edge; Home rows 44 left / 40 right.
