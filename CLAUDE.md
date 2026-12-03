@AGENTS.md

## Claude Code

- After any change to the Xbox app's UI or behavior, run the `verify-on-xbox` skill
  (`.claude/skills/verify-on-xbox`) before saying it works.
- Before implementing a screen or interaction, check how Silo's Android TV / Apple TV app does it
  (sources in docs/parity.md) and say which file you matched.
- The console scripts find the Xbox themselves: `XBOX_HOST` if set, else `XBOX.lan`, `XBOX.local`, `XBOX`,
  `xbox.home.arpa` (first Device Portal that answers; `scripts/xbox-host.sh`). Only if none answers, ask the user
  for the console's name or IP (Dev Home shows it).
