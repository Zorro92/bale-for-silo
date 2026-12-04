# UI spec workflow

This folder holds the UI specification and its tools. It is written to be platform-neutral: Part A of the spec
(platform inputs, tokens, formulas) can serve any app or surface; Part B is one app's surface (Bale's TV pages).

## Files

- `ui-spec.md`: the source of truth for layout and look.
- `ui-layout-gen.py`, `ui-layout-pages.py`, `ui-layout-overlays.py`: render the pages from the spec's tokens and
  formulas (`uv run python -I docs/ui/ui-layout-gen.py xbox|tvos|roku [peek]`). Sample content comes from a private
  JSON file named by `BALE_MOCK_DATA`; without it they draw neutral placeholders. Never commit that file or renders
  made from it.
- `behavior-spec.md`: what happens on input (focus, Back, returns, timing). Approved 12-03; replaces ui-spec §6/§7. Same workflow and ownership as `ui-spec.md`.
- `focus-building-blocks.md`: the shared focus building blocks pages must use.

## Workflow

1. **Spec first.** Every layout or look change starts in `ui-spec.md`: a token, a formula or a rule. Never tune a
   number directly in code.
2. **Render.** Re-render the affected pages with the generators and compare.
3. **Approve.** The owner approves the render.
4. **Build.** Code reads every size from the token module (Bale: `LayoutTokens` in Bale.Core), computed from the
   platform inputs with the same formulas; tests compare it with the generators' numbers.

## Who writes what

- **The spec is written by the main thread with the owner**, who has the full picture of how it should look.
  Delegated agents and subagents don't edit `ui-spec.md` unless their brief gives the exact wording; they report
  proposed spec changes instead.
- **Ask before deviating.** If anything seems to require deviating from the spec or from your brief, stop and ask
  the parent first. Never decide it alone.
- When a delegated agent finishes, the parent reviews its diff against the spec and asks the agent the reason for
  any deviation before accepting or reverting it.
