# Xbox hardware decoder corruption

**Short version: the console's shared hardware video decoder can get into a state where it outputs corrupt frames for every
app until the console restarts. It is not Bale's route, pool, stage or the file. Only a full console restart is known to
clear it.**

## Symptom

Blocky, smeared macroblocks and wrong, saturated colours across the whole picture, as if reference frames were wrong. Audio
and timing stay normal (0 dropped frames). It shows on hardware-decoded video only.

## Console evidence, 2026-11-29

Series X, Developer Mode, OS 26100, Bale 0.2.826 (`e66e0f5`). A 1080p HEVC Main10 10-bit SDR MKV film, played at the same
position (about 5–6 min in) four ways:

| Test | Route (log) | Decoder | Picture |
|---|---|---|---|
| 1. Default | `route=ffmpeg system decoder passthrough`, `subtype=HEVCES`, `engine output=bgra frames=p010` | Media Foundation system decoder (console hardware), compressed samples | Corrupt |
| 2. `ffmpeg-tune decoder=auto` | `Bale D3D11 decoder pool: 8 surfaces 1920x1152 (codec 172…)`, `subtype=P010 … COMPRESSED=0` | FFmpeg d3d11va (same console hardware through DXVA) | Corrupt |
| 3. Bale stopped and started (Device Portal), default route | as 1 | system decoder | Still corrupt |
| 4. `ffmpeg-tune decoder=software` | FFmpeg software | CPU (libavcodec) | **Clean** |
| 5. Full console restart, default route | as 1 | system decoder | **Clean** |

Both hardware paths fail on the same frames and software decode of the same bytes is clean, so the data, demuxer and
Bale's engine are fine; the shared decode hardware (or its driver/firmware state) is not. Before this: about a day of heavy
D3D12 compute on the console (rav1g's test player and Bale's rav1g route, including seek/flush/resume tests), and, just
before, a 1080p H.264 title on the system decoder. Earlier cases (2026-11-18 and before) all followed heavy D3D12 use, once
with a device removal, and an app restart cleared those; this one survived it. The screenshots and raw logs are kept
locally, not in the repository.

Not the same issue: the first-10-bit-output-after-boot slowdown (fixed by capping output at display depth) and the msvproc
leak on 4K SDR downscale (fixed by bale_gpu's own downscale).

## Public reports

Checked on 2026-11-29 (research by two models; each source opened or its title confirmed unless marked).

- **Xbox, a close match.** moonlight-xbox [#303](https://github.com/TheElixZammuto/moonlight-xbox/issues/303) (open,
  2026-10-11): on a Series S, after other media apps (Netflix, YouTube, Disney+), Moonlight's FFmpeg d3d11va stream fills
  with artifacts, sometimes "the colors just being extremely wrong" across the screen; restarting the decoder does not
  help, only an Xbox restart does. A maintainer could not reproduce it yet and noted packet errors in the reporter's log.
  It links a [Reddit report](https://www.reddit.com/r/MoonlightStreaming/s/n6N3rtm7xI) where it took about an hour to
  appear (not opened: the site blocks automated reads).
- **Xbox, not the same.** moonlight-xbox [#190](https://github.com/TheElixZammuto/moonlight-xbox/issues/190) /
  [PR #274](https://github.com/TheElixZammuto/moonlight-xbox/pull/274): HEVC errors that build up on static content in a
  stream and clear with periodic keyframes; nothing persists. Plex
  [668474](https://forums.plex.tv/t/xbox-series-x-plex-app-transcoding-everything/668474) (2020, green artifacts on some
  files) and [930851](https://forums.plex.tv/t/dolby-vision-is-very-broken/930851) (2025, Dolby Vision hangs; post 10
  guesses the decoder "is strictly configured to use the Extradata header"): file-specific, not state that persists.
- **The same AMD decoder family stuck until reboot (Linux amdgpu, not Xbox).** drm/amd
  [#5535](https://gitlab.freedesktop.org/drm/amd/-/work_items/5535) (2026-07, VCN ring reset reports success while the
  block stays broken), [#6183](https://gitlab.freedesktop.org/drm/amd/-/work_items/6183) (2026-11, VCN power gating fails
  after the SMU stops responding), [#3100](https://gitlab.freedesktop.org/drm/amd/-/issues/3100) (2024, vcn_dec ring
  timeout); Mesa [#8217](https://gitlab.freedesktop.org/mesa/mesa/-/issues/8217) (2023, Navi21: GPU hang and occasional
  corrupted buffers in hardware decode) and [#9728](https://gitlab.freedesktop.org/mesa/mesa/-/issues/9728) (2023, a bad
  stream can take down the graphics stack). Different OS and driver; the closest documented mechanism.
- **Recovery on Windows after a device reset** (unconfirmed: Bugzilla refused automated reads): Firefox bug 1409176
  recreates the decoder on `DXGI_ERROR_DEVICE_RESET`. Helps a process that sees the reset; not corruption that outlives the
  process.
- **Nothing found:** a Microsoft Q&A or Xbox developer forum report; an OS update, decoder flush or surface count that
  clears it; any app (Kodi, VLC, Moonlight, Plex, Jellyfin) that detects corrupt frames and falls back on its own. They
  fall back only on decoder errors or a lost device; users switch hardware decoding off by hand.

## What clears it and what Bale could do

- **Known fix:** a full console restart. Confirmed on 2026-11-29: right after it, the same position decoded clean on the
  default route (test 5). That also rules out the file's codec setup data (the Plex "extradata" guess): the same file and
  route that were corrupt before the restart were clean after it.
- **Testing rule:** restart the console after long rav1g (D3D12 compute) sessions before judging hardware-decoded playback.
- **Device-local preference (2026-11-30; renamed 2026-12-01):** Settings › Playback › Video › Hardware Decoding offers **On** (the existing
  default) and **4K Only** (FFmpeg software inside the supported envelopes at 1080p and below; larger or unsupported
  video keeps the existing route, AV1 unchanged). HDR and Dolby Vision base layers reuse the existing stages. An
  owner-approved deviation from the official Silo clients; console checks pending. See [software-decode.md](software-decode.md).
- **Later option (not built):** an experimental start-of-playback check that
  decodes a short known clip in hardware and compares it with the expected output, falling back to software on a mismatch.
