<!-- Moved verbatim from AGENTS.md on 2026-12-03. -->

# Console scripts and debug tools

The scripts find the console themselves: `XBOX_HOST` if set, else the first of `XBOX.lan`, `XBOX.local`, `XBOX`,
`xbox.home.arpa` whose Device Portal answers (`scripts/xbox-host.sh`; `XBOX_HOST_CANDIDATES` overrides the list).
A name the router keeps up to date beats a fixed IP, since the console's address is often a dynamic lease:

```sh
./scripts/deploy-xbox.sh        # install the CI build of HEAD (waits for CI) and launch it
./scripts/xbox-signin.sh        # sign the console user back in after a restart/dev-mode update (deploy runs it; launch 400 = signed out)
./scripts/export-logo.sh        # regenerate the package logo PNGs from assets/logo/*.svg (needs resvg; PNGs are committed)
./scripts/bale-debug.sh log     # follow the live log
./scripts/bale-debug.sh press down down a     # real gamepad input: up down left right a b menu view lb rb lt rt
./scripts/bale-debug.sh key escape            # real keystrokes
./scripts/bale-debug.sh type dune             # typed text
./scripts/bale-debug.sh focus                 # what has focus, and its text
./scripts/bale-debug.sh where                 # page, overlays, focus, status and on-screen controls
./scripts/bale-debug.sh alive                 # running / hung / stopped (+ newest crash dump) via Device Portal; failed or long requests say the same
./scripts/bale-debug.sh home                  # fresh Browse/Home for the current profile; clear Back/Forward history; never pick a profile
./scripts/bale-debug.sh open <content-id> [file=<fileId>]  # wait for Detail, select the exact version, focus Play
./scripts/bale-debug.sh play <content-id> [file=<fileId>] [start=<seconds>]  # normal Play path; wait for player state + plan delivery
./scripts/bale-debug.sh play-url <url> [start=<seconds>]  # debug HTTP file through the real player; no Silo session
./scripts/bale-debug.sh media-fault outage=40  # simulated server outage for every Rust media request/read (0 ends); no args = recovery counters
./scripts/bale-debug.sh media-fault empty-tail=3  # next HLS mount: the playlist's last 3 segments hold no media (server 4bee8f8)
python3 -I scripts/serve-media.py ./test-clips --port 8765  # read-only HTTP ranges; see --help for bind/firewall
./scripts/bale-debug.sh play                  # no id: resume the active player after a paused seek
./scripts/bale-debug.sh navlog [N]            # last 1–200 page/input/player events, default 50
./scripts/bale-debug.sh wait page Detail      # wait up to 8 s, then print where (also loaded / text / focus)
./scripts/bale-debug.sh wait --timeout 12000 text "Clear filters"  # 0–15000 ms; HTTP 408 keeps the where body
./scripts/bale-debug.sh caps                  # installed decoders, display modes, audio mix and baseline
./scripts/bale-debug.sh caps gpu              # D3D11 decode; D3D12 app-mode adapters/compute, game mode and console model
./scripts/bale-debug.sh audio-probe           # IEC 61937 bitstream/PCM formats the audio endpoint takes in exclusive mode now (IsFormatSupported only; docs/audio-passthrough.md)
./scripts/bale-debug.sh audio-out-test 5 440 channels=8  # bale_gpu exclusive-mode output (offload fallbacks): tone on front L/R, 2/6/8 ch 24-in-32, drift, underruns, sync; uisounds=off; 409 during playback (docs/audio-passthrough.md)
./scripts/bale-debug.sh audio-out-test variants  # Initialize variants (offload first, flags/timing, properties, formats, AC-3/E-AC-3): fresh client per row, never started
./scripts/bale-debug.sh playtest "https://example.org/public.mp4" 3  # muted built-in-player probe; 1–10 s (default 3)
timeout 300 ./scripts/bale-debug.sh playtest suite 3  # Chromium codec samples, sequential; needs a larger outer timeout
./scripts/bale-debug.sh playtest-ffmpeg @/tmp/x 30 software  # debug FFmpegInteropX; URL, @file or suite; 1–60 s; auto|software|system
./scripts/bale-debug.sh playtest-ffmpeg @/tmp/x 30 software threads=4 10bit=off rate=0.75 ahead=8 delay=1 prio=1  # debug-only tuning, no rebuild
./scripts/bale-debug.sh ffmpeg policy        # next real-player attempt; policy (default)|off; HLS unchanged
./scripts/bale-debug.sh suboverlay load "https://example.org/x.ass" [font-url...]  # own subtitle renderer over the open player (.srt/.vtt by extension, else ASS); also clear, stats (default)
./scripts/bale-debug.sh goto "Unwatched#2"     # setup only: focus the second matching control
./scripts/bale-debug.sh targets               # controls goto can reach
./scripts/bale-debug.sh tree                  # visible element tree with bounds
./scripts/xbox-screenshot.sh out.png          # what's on the TV
./scripts/xbox-logs.sh                        # the log file (survives crashes)
```

For playback setup, prefer `home` + `open`/`play` using content ids from `bale-cli search/detail`.
Home/Open wait up to 30 seconds; Play waits up to 90 seconds for ready/error. `start=` specifies
source seconds without resume rewind. All require the already selected profile. After two navigation
failures in a row, stop and use `home`/`open` instead of retrying keys. Use `navlog` and the local
`${XDG_STATE_HOME:-$HOME/.local/state}/bale-debug/commands.log` (override: `BALE_DEBUG_COMMAND_LOG`)
for diagnosis. The script logs each invocation, status and first response line with URLs/credentials
and typed text redacted; HTTP 404/408/409 also warn on stderr when stdout is redirected.

Use `targets` and `goto` only to get into position for a test. `goto` matches a control's name,
automation name or read text (case-insensitively); append `#N` for the Nth match. It refocuses once when
a rail redirects entry to its remembered item, and exits non-zero on no match or if focus still lands
elsewhere, so chain the next keys with `&&`. Drive the behavior under test with real `key`/`press` input,
not `goto`.

Debug `layout v2=on|off` previews the token-based Home, library landing and Detail layout on the
next launch. It defaults to off. `layout` shows the active and saved values, and `layout reset` clears
the saved preview switches.
