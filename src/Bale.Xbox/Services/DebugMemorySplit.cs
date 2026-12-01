#if DEBUG_SERVER
using System.Globalization;

namespace Bale.Xbox.Services;

/// <summary>Counted components only; unknown/native framework allocations remain in the residual.</summary>
internal static class DebugMemorySplit
{
    private const decimal MiB = 1024m * 1024m;

    internal static string Describe(ulong? total, ulong? video, ulong? core, ulong? gpu, ulong? rav1g,
        ulong managed, ulong? artwork, ulong? ffmpeg = null)
    {
        // Round each top-level component once, then subtract those displayed values so the line adds up.
        static decimal? Amount(decimal? bytes) => bytes is { } value
            ? decimal.Round(value / MiB, 1, MidpointRounding.AwayFromZero) : null;
        static string Number(decimal? value) => value?.ToString("0.#", CultureInfo.InvariantCulture) ?? "n/a";
        static string Heap(decimal? rounded, decimal? bytes) => rounded == 0 && bytes > 0 ? "<0.1" : Number(rounded);
        var all = Amount(total);
        var vid = Amount(video);
        var c = Amount(core);
        var g = Amount(gpu);
        var r = Amount(rav1g);
        var net = Amount(managed) ?? 0;
        var art = Amount(artwork);
        var ff = Amount(ffmpeg);
        var rustBytes = core is null && gpu is null && rav1g is null ? (decimal?)null
            : (decimal)(core ?? 0) + (gpu ?? 0) + (rav1g ?? 0);
        var rust = Amount(rustBytes);
        var partial = rust is not null && (c is null || g is null || r is null) ? " counted" : "";
        var residual = all - (vid ?? 0) - (ff ?? 0) - (rust ?? 0) - net - (art ?? 0);
        var other = residual is { } remaining ? Math.Max(0, remaining) : (decimal?)null;
        // Independent samples and approximate sizes can overlap or exceed app usage. Never imply negative memory.
        var excessBytes = total is { } usage
            ? Math.Max(0, (decimal)(video ?? 0) + (ffmpeg ?? 0) + (rustBytes ?? 0) + managed + (artwork ?? 0) - usage) : 0;
        var excessAmount = Math.Max(Amount(excessBytes) ?? 0, -(residual ?? 0));
        var excess = excessAmount > 0 || excessBytes > 0
            ? $"; counted parts exceed total by {Heap(excessAmount, excessBytes)} MiB (estimates/sample timing)" : "";
        return $"Memory split: total {Number(all)} MiB = video {Number(vid)} (Bale/fork GPU, swap-chain estimate) + FFmpeg {Heap(ff, ffmpeg)} + Rust {Heap(rust, rustBytes)}{partial}"
            + $" (core {Heap(c, core)}, gpu {Heap(g, gpu)}, rav1g {Heap(r, rav1g)}) + .NET {Number(net)}"
            + $" + artwork {(art is null ? "n/a" : "~" + Number(art))} + other {Number(other)} (UI framework, system decode/MF, driver, uncounted){excess}";
    }
}
#endif
