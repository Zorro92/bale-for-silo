# Native FFmpeg source patches

`build-ffmpeg-native.ps1` applies the patches of the selected patch set (`$patchSets` in the
build script, `git apply` in `Libs/ffmpeg`) before the unchanged upstream `Build-FFmpeg.ps1` runs.

- Each patch set names its patches and the only files they may change (`p1`:
  `libavcodec/libdav1d.c`; `p2`: `libavutil/mem.c`, `libavutil/mem.h`). No configure,
  build-flag, dependency or other library changes.
- Every change to this folder needs a new patch set name: pass it as the `patch_revision`
  workflow input (`p1`, `p2`, ...). It becomes part of the package version
  (`8.1.2-bale.dav1d.1.5.4.p1`) and release tag (`native-ffmpeg-8.1.2-dav1d-1.5.4-p1`), and
  `scripts/ffmpeg-native.json` records it as `patch_revision`.
- `SOURCES.txt` lists each patch with its SHA256, the patch files are release assets, and
  `ffmpeg-native-sources.tar.gz` is taken from the patched tree (LGPL corresponding source).
- Patches must keep default FFmpeg behavior unchanged for callers that don't opt in.

| Patch | Purpose |
|---|---|
| `0001-libdav1d-user-picture-buffers.patch` (set `p1`, FFmpeg 8.1.2) | When the caller replaces `get_buffer2`, libdav1d asks it for picture memory (validated against dav1d's allocator contract) and falls back to the internal pool otherwise. Used by the zero-copy path to decode into GPU-readable memory. |
| `0002-libavutil-heap-byte-count.patch` (set `p2`, FFmpeg 9.1) | `av_bale_heap_bytes()` returns the bytes currently held by the `av_malloc` family (one relaxed atomic add/subtract per allocation and free, sized with `_aligned_msize`; 0 where the allocator can't report sizes). For Bale's debug memory split. Allocation behaviour is unchanged; the export is the only ABI addition. |
