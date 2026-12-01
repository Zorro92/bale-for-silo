#if DEBUG_SERVER
using System.Globalization;

namespace Bale.Xbox.Services;

/// <summary>Counted components only; unknown/native framework allocations remain in the residual.</summary>
internal static class DebugMemorySplit
{
    private const decimal MiB = 1024m * 1024m;

    internal static string Describe(ulong? total, ulong? video, ulong? core, ulong? gpu, ulong? rav1g,
        ulong managed, ulong? artwork)
    {
        // Round each independent counter once, then sum/subtract those displayed values so the line adds up.
        static decimal? Amount(ulong? bytes) => bytes is { } value
            ? decimal.Round(value / MiB, 1, MidpointRounding.AwayFromZero) : null;
        static string Number(decimal? value) => value?.ToString("0.#", CultureInfo.InvariantCulture) ?? "n/a";
        var all = Amount(total);
        var vid = Amount(video);
        var c = Amount(core);
        var g = Amount(gpu);
        var r = Amount(rav1g);
        var net = Amount(managed) ?? 0;
        var art = Amount(artwork);
        var rust = c is null && g is null && r is null ? (decimal?)null : (c ?? 0) + (g ?? 0) + (r ?? 0);
        var partial = rust is not null && (c is null || g is null || r is null) ? " counted" : "";
        var other = all - (vid ?? 0) - (rust ?? 0) - net - (art ?? 0);
        return $"Memory split: total {Number(all)} MiB = video {Number(vid)} + Rust {Number(rust)}{partial}"
            + $" (core {Number(c)}, gpu {Number(g)}, rav1g {Number(r)}) + .NET {Number(net)}"
            + $" + artwork {(art is null ? "n/a" : "~" + Number(art))} + other {Number(other)} (UI framework, system, uncounted)";
    }
}
#endif
