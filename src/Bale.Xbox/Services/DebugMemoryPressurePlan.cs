#if DEBUG_SERVER
using System.Globalization;

namespace Bale.Xbox.Services;

/// <summary>What a POST /mem-pressure asks for (docs/ui-memory.md, "Memory pressure").</summary>
internal enum DebugMemoryPressureKind { Cpu, Gpu, Release }

/// <summary>
/// One POST /mem-pressure: exactly one of cpu=&lt;MiB&gt;, gpu=&lt;MiB&gt; (1–4096, plain digits without a leading zero)
/// or action=release. scripts/bale-debug.sh `mem pressure` sends the same forms (DebugPlaytestScriptTests pairs them).
/// </summary>
internal readonly record struct DebugMemoryPressureRequest(DebugMemoryPressureKind Kind, int MiB)
{
    public const int MaxMiB = 4096;
    public const string Usage = "usage: GET /mem-pressure (what is held) or POST /mem-pressure?cpu=<MiB> | gpu=<MiB> | action=release (MiB 1-4096)\n";

    public ulong Bytes => (ulong)MiB * DebugMemoryPressurePlan.MiB;

    public static bool TryParse(IReadOnlyDictionary<string, string> query, out DebugMemoryPressureRequest request)
    {
        request = default;
        if (query.Count != 1) return false;
        var (key, value) = query.First();
        if (key == "action")
        {
            if (value != "release") return false;
            request = new(DebugMemoryPressureKind.Release, 0);
            return true;
        }
        if (key is not ("cpu" or "gpu") || value.Length is < 1 or > 4 || value[0] == '0'
            || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var mib) || mib > MaxMiB)
            return false;
        request = new(key == "cpu" ? DebugMemoryPressureKind.Cpu : DebugMemoryPressureKind.Gpu, mib);
        return true;
    }
}

/// <summary>
/// Limit arithmetic of `mem pressure`, shared with the Linux tests: how much may be added now, the chunks it is taken in,
/// and when held pressure has to go. App memory counts CPU and GPU in one 3328 MiB pool on the console (AGENTS.md,
/// "Console resource limits"; memprobe reached 3251 MiB of touched CPU memory), so both kinds use the same ceiling.
/// </summary>
internal static class DebugMemoryPressurePlan
{
    public const ulong MiB = 1024 * 1024;

    /// <summary>Allocation unit: 64 MiB native blocks, and bale_gpu memprobe's largest texture (4096×4096 RGBA8).</summary>
    public const ulong ChunkBytes = 64 * MiB;

    /// <summary>Kept free below AppMemoryUsageLimit: no request may take App memory past limit − 200 MiB.</summary>
    public const ulong HeadroomBytes = 200 * MiB;

    /// <summary>Held pressure is dropped at once when App memory (Bale's own growth included) comes this close to the limit.</summary>
    public const ulong ShedBytes = 100 * MiB;

    /// <summary>The memprobe device's two 64 MiB copy-timing textures: its first step creates them, with the device.</summary>
    public const ulong GpuPairBytes = 2 * ChunkBytes;

    public static ulong Ceiling(ulong limit) => limit > HeadroomBytes ? limit - HeadroomBytes : 0;

    /// <summary>What may still be added without taking App memory above the ceiling.</summary>
    public static ulong Room(ulong usage, ulong limit) => Ceiling(limit) is var ceiling && usage < ceiling ? ceiling - usage : 0;

    public static bool Fits(ulong usage, ulong limit, ulong bytes) => bytes <= Room(usage, limit);

    /// <summary>App memory already above the ceiling of this limit (a lower limit is coming, or Bale grew).</summary>
    public static bool AboveCeiling(ulong usage, ulong limit) => usage > Ceiling(limit);

    public static bool MustShed(ulong usage, ulong limit) => usage >= limit || limit - usage < ShedBytes;

    /// <summary>Why a request is refused before anything is allocated, or null when it fits now.</summary>
    public static string? Refusal(DebugMemoryPressureRequest request, ulong usage, ulong limit, bool gpuFresh)
    {
        if (request.Kind == DebugMemoryPressureKind.Gpu && gpuFresh && request.Bytes < GpuPairBytes)
            return $"refused: the first gpu request must be at least {GpuPairBytes / MiB} MiB (its device starts with two 64 MiB copy-timing textures)\n";
        if (request.Kind == DebugMemoryPressureKind.Release || Fits(usage, limit, request.Bytes)) return null;
        return $"refused: +{request.MiB} MiB would take App memory from {Text(usage)} to {Text(usage > ulong.MaxValue - request.Bytes ? ulong.MaxValue : usage + request.Bytes)},"
            + $" above the ceiling {Text(Ceiling(limit))} (AppMemoryUsageLimit {Text(limit)} - 200 MiB); at most {Room(usage, limit) / MiB} MiB fits now\n";
    }

    /// <summary>A CPU request in allocation order: whole 64 MiB chunks, then the remainder.</summary>
    public static IReadOnlyList<ulong> Chunks(ulong bytes)
    {
        var chunks = new List<ulong>();
        for (var left = bytes; left > 0; left -= chunks[^1]) chunks.Add(Math.Min(left, ChunkBytes));
        return chunks;
    }

    /// <summary>
    /// A GPU request as bale_memprobe_step calls: (bytes passed, bytes it adds). On a fresh device the first call passes 0
    /// and creates the 128 MiB timing pair, which counts toward the request; later calls add at most one 64 MiB texture each,
    /// so the ceiling is checked before every texture.
    /// </summary>
    public static IReadOnlyList<(ulong Step, ulong Adds)> GpuSteps(ulong bytes, bool fresh)
    {
        var steps = new List<(ulong Step, ulong Adds)>();
        if (fresh)
        {
            if (bytes < GpuPairBytes) return steps;
            steps.Add((0, GpuPairBytes));
            bytes -= GpuPairBytes;
        }
        foreach (var chunk in Chunks(bytes)) steps.Add((chunk, chunk));
        return steps;
    }

    public static string Text(ulong bytes) => (bytes / (double)MiB).ToString("0.0", CultureInfo.InvariantCulture) + " MiB";

    /// <summary>The `mem` "Memory pressure:" line. Without it = App memory minus what the tool holds: Bale's own memory.</summary>
    public static string Describe(ulong cpuBytes, int cpuBlocks, ulong gpuBytes, ulong usage, ulong limit)
    {
        var held = cpuBytes + gpuBytes;
        return $"held {Text(held)} (cpu {Text(cpuBytes)} in {cpuBlocks.ToString(CultureInfo.InvariantCulture)} blocks · gpu {Text(gpuBytes)})"
            + $" · App memory without it {Text(usage > held ? usage - held : 0)} · ceiling {Text(Ceiling(limit))} (limit - 200 MiB)"
            + $" · room {Text(Room(usage, limit))}";
    }

    /// <summary>One AppMemoryUsageIncreased/Decreased event (raised when the usage level changes).</summary>
    public static string LevelEvent(bool increased, string level, ulong usage, ulong limit, ulong held) =>
        $"usage {(increased ? "increased" : "decreased")} to {level} at {Text(usage)} of {Text(limit)}"
        + $" (pressure {Text(held)}, without it {Text(usage > held ? usage - held : 0)})";

    /// <summary>One AppMemoryUsageLimitChanging event (raised just before the limit changes).</summary>
    public static string LimitEvent(ulong oldLimit, ulong newLimit, string level, ulong usage, ulong held) =>
        $"limit changing {Text(oldLimit)} -> {Text(newLimit)} at {Text(usage)}, level {level} (pressure {Text(held)})";
}

internal enum DebugMemoryEvent { Increased, Decreased, LimitChanging }

/// <summary>MemoryManager's level and limit events since launch, for the `mem` "Memory events:" line.</summary>
internal sealed class DebugMemoryEventLog
{
    private readonly object _gate = new();
    private readonly int[] _counts = new int[3];
    private string? _last;
    private long _lastMs;

    internal void Record(DebugMemoryEvent kind, string detail, long nowMs)
    {
        lock (_gate)
        {
            _counts[(int)kind]++;
            _last = detail;
            _lastMs = nowMs;
        }
    }

    internal string Describe(long nowMs)
    {
        lock (_gate)
        {
            var counts = $"increased={_counts[0].ToString(CultureInfo.InvariantCulture)} decreased={_counts[1].ToString(CultureInfo.InvariantCulture)}"
                + $" limit-changing={_counts[2].ToString(CultureInfo.InvariantCulture)}";
            return _last is null ? counts
                : $"{counts} · last: {_last}, {(Math.Max(0, nowMs - _lastMs) / 1000).ToString(CultureInfo.InvariantCulture)} s ago";
        }
    }
}
#endif
