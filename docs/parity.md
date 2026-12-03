<!-- Moved verbatim from AGENTS.md on 2026-12-03. -->

# Where to look in the official Silo apps

Where to look:

| Question | Source |
|---|---|
| Sizes, colors, type, components | `Silo-Server/silo-android` → `androidTvApp/src/androidMain/kotlin/org/siloserver/silo/tv/ui/{theme,components,shell,screens}` |
| Information architecture, focus model, motion | `Silo-Server/silo-apple` → `docs/skyline-design-guide.md`, `docs/tvos-focus.md` |
| What a screen looks like **today** | The real app: `scripts/silo-tv-reference.sh` runs the newest official Android TV APK in an emulator here (screenshot it next to Bale). The repo PNGs (`ui-validation/`, `tvos-detail/`) are months old and no longer match. |
| API behavior and payloads | `Silo-Server/silo-server` → `contracts/api/v2/openapi.json`; the Android `shared` module for how clients use it |

Read the Kotlin with `gh api repos/Silo-Server/silo-android/contents/<path> --jq .content | base64 -d`.

**Unit mapping.** Xbox lays out at 960×540 effective pixels, the same canvas as Android TV's dp, so
Android geometry maps 1:1 (`88.dp` → `88`). Android text is `sp × 0.86` (the TV app's
`TvUiFontScale`), so `15.5.sp` → `13.3`. The tvOS/mockup values in the Skyline guide are 1920×1080
px: halve them. Prefer the tvOS values when the two disagree (owner, 2026-12-01).
