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
| 1 | All | Left/right content inset is 44 epx, inside Microsoft's 48 epx title-safe margin; affects the BALE wordmark, Home hero text, row titles, the first focused card and the avatar | Android TV `Spacing.safeAreaX` 44 dp (tvOS `safeAreaX` 88 pt) | Raise to 48 epx app-wide (`SkylineBrowseRailInset` and the page insets that use 44) | open |
| 2 | Search, Calendar | Inset is 40 epx: search box, filter chips, day pills, the left arrow | Android TV `Spacing.safeArea` 40 dp | Same inset as item 1 | open |
| 3 | Search results | The sixth column runs past the right safe line, almost to the screen edge (`SearchPage.xaml` `Results` right padding 8) | — | Right padding to the safe margin; fewer or narrower columns if needed | open |
| 4 | Series Detail | With an episode card focused, its title and air date sit in the bottom 27 epx | — | Scroll the episode row higher when it has focus, or a bottom inset | open |
| 5 | Settings | "Bale 0.2.838" at the bottom of the rail is just below the bottom safe line (non-critical text) | — | Lift it with the bottom inset | open |
| … | | Owner's concerns to add | | | |

Title-safe findings come from the 2026-11-30 pass on 0.2.838 (screenshots with a 5 % overlay, 96 × 54 px at 1080p).
Already inside the safe area: the player's controls and Options panel, Detail's hero, Settings' content, the
profile menu and Who's Watching.

## tvOS comparison

The maintainer recommends the tvOS app as the UI reference (2026-11-30). A first, unverified comparison is in [tvos-ui-comparison.md](tvos-ui-comparison.md); the repo's App Store screenshots (silo-apple `project-images/app-store/apple-tv/`, 2026-11-25) show Home, both Detail pages and Who's Watching and look close to Bale. Screenshots of the top-bar menus, the player, its playback menu, Next Up and the A–Z rail are to be asked of the maintainer.

## Related open decisions

- Text below Microsoft's minimum sizes (`docs/store-readiness.md`, "Decisions for the owner").
- Accessibility work, deferred (same file): high contrast and contrast over artwork fit naturally into this review.
