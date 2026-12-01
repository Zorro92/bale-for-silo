#if DEBUG_SERVER
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Windows.System;

namespace Bale.Xbox.Services;

/// <summary>
/// `mem pressure` (docs/ui-memory.md, "Memory pressure"): native blocks or D3D11 textures held in Bale's process until
/// released, to see whether the platform gives back the memory a Home return leaves with the XAML framework and the
/// compositor once Bale nears its limit. Requests run on a dedicated worker (DebugServer.Memory.cs), never on the UI
/// thread. No request may take App memory past limit − 200 MiB, and held pressure goes at once on OverLimit, on a limit
/// that drops below it or when App memory comes within 100 MiB of the limit, so the platform never ends the app over it.
/// Also logs MemoryManager's level and limit events from launch, with or without pressure.
/// </summary>
internal static class DebugMemoryPressure
{
    private static readonly object Gate = new();
    // Capacity is reserved before each allocation, so a block is never allocated without an owner.
    private static readonly List<nint> Blocks = new(64);
    // Steps and the destroy are serialized under Gate. The memprobe device has no D3D11_CREATE_DEVICE_SINGLETHREADED and
    // D3D11 has no thread affinity, so request workers, the watch and event threads may take turns with it.
    private static DebugMemprobeGpu? _gpu;
    // Written under Gate, read without it by `mem` and the watch.
    private static long _cpuBytes;
    private static long _gpuBytes;
    private static int _cpuBlocks;
    // Bumped by every release: an allocation in flight stops before its next chunk.
    private static int _generation;
    private static Timer? _watch;
    private static int _subscribed;
    private static readonly DebugMemoryEventLog Events = new();

    internal static ulong HeldBytes => (ulong)(Volatile.Read(ref _cpuBytes) + Volatile.Read(ref _gpuBytes));

    internal static string Level(AppMemoryUsageLevel level) => level switch
    {
        AppMemoryUsageLevel.Low => "Low",
        AppMemoryUsageLevel.Medium => "Medium",
        AppMemoryUsageLevel.High => "High",
        AppMemoryUsageLevel.OverLimit => "OverLimit",
        _ => ((int)level).ToString(CultureInfo.InvariantCulture),
    };

    private static (ulong Usage, ulong Limit, string Level) Read() =>
        (MemoryManager.AppMemoryUsage, MemoryManager.AppMemoryUsageLimit, Level(MemoryManager.AppMemoryUsageLevel));

    private static string Hr(int hr) => $"0x{unchecked((uint)hr):X8}";

    /// <summary>The `mem` "Memory pressure:" line.</summary>
    internal static string Describe(ulong usage, ulong limit) => DebugMemoryPressurePlan.Describe(
        (ulong)Volatile.Read(ref _cpuBytes), Volatile.Read(ref _cpuBlocks), (ulong)Volatile.Read(ref _gpuBytes), usage, limit);

    /// <summary>The `mem` "Memory events:" line.</summary>
    internal static string DescribeEvents() => Events.Describe(Environment.TickCount64);

    /// <summary>GET /mem-pressure.</summary>
    internal static string Status()
    {
        var (usage, limit, level) = Read();
        return $"Memory pressure: {Describe(usage, limit)}\nApp memory: {DebugMemoryPressurePlan.Text(usage)} of "
            + $"{DebugMemoryPressurePlan.Text(limit)} · level {level}\nMemory events: {DescribeEvents()}\n";
    }

    /// <summary>A cpu/gpu request, on the route's dedicated worker. Adds to what is held; nothing is freed here.</summary>
    internal static (string Status, string Body) Allocate(DebugMemoryPressureRequest request)
    {
        var generation = Volatile.Read(ref _generation);
        var gpu = request.Kind == DebugMemoryPressureKind.Gpu;
        bool fresh;
        lock (Gate) fresh = _gpu is null;
        var (usage, limit, _) = Read();
        if (DebugMemoryPressurePlan.Refusal(request, usage, limit, fresh) is { } refusal)
        {
            Log.Info("Memory pressure: " + refusal.TrimEnd());
            return ("409 Conflict", refusal);
        }

        var timer = Stopwatch.StartNew();
        ulong added = 0;
        var pieces = 0;
        string? stop = null;
        DebugMemprobeGpu.Sample? last = null;
        try
        {
            if (gpu)
            {
                lock (Gate)
                {
                    if (Volatile.Read(ref _generation) != generation) stop = "released meanwhile";
                    else if (_gpu is null)
                    {
                        try { _gpu = new DebugMemprobeGpu(d3d12: false); }
                        catch (Exception ex)
                        {
                            // Missing exports (an older bale_gpu.dll) or a device that cannot be created: nothing is held.
                            Log.Info($"Memory pressure: gpu unavailable hr={Hr(ex.HResult)}");
                            return ("500 Internal Server Error", $"gpu pressure unavailable: no bale_gpu memprobe D3D11 device (hr={Hr(ex.HResult)})\n");
                        }
                    }
                }
                foreach (var (step, adds) in DebugMemoryPressurePlan.GpuSteps(request.Bytes, fresh))
                {
                    if (stop is not null) break;
                    var now = Read();
                    if (!DebugMemoryPressurePlan.Fits(now.Usage, now.Limit, adds)) { stop = "the next texture would cross the ceiling"; break; }
                    lock (Gate)
                    {
                        if (Volatile.Read(ref _generation) != generation || _gpu is null) { stop = "released meanwhile"; break; }
                        var hr = _gpu.Step(step, out var sample);
                        last = sample;
                        Volatile.Write(ref _gpuBytes, (long)sample.Bytes);
                        if (hr < 0 || sample.RemovedHr < 0)
                        {
                            // bale_memprobe_step: never retry a failed step. The device goes, with every texture it holds.
                            _gpu.Dispose();
                            _gpu = null;
                            Volatile.Write(ref _gpuBytes, 0);
                            stop = $"gpu step failed hr={Hr(hr)} stage={sample.Stage} removed={Hr(sample.RemovedHr)}; all gpu pressure released";
                            break;
                        }
                    }
                    added += adds;
                    pieces++;
                }
            }
            else
            {
                foreach (var chunk in DebugMemoryPressurePlan.Chunks(request.Bytes))
                {
                    var now = Read();
                    if (!DebugMemoryPressurePlan.Fits(now.Usage, now.Limit, chunk)) { stop = "the next chunk would cross the ceiling"; break; }
                    lock (Gate)
                    {
                        if (Volatile.Read(ref _generation) != generation) { stop = "released meanwhile"; break; }
                        try { AllocateBlock(chunk); }
                        catch (OutOfMemoryException ex) { stop = $"allocation failed hr={Hr(ex.HResult)}"; break; }
                    }
                    added += chunk;
                    pieces++;
                }
            }
        }
        finally { StartWatch(); }

        var after = Read();
        var summary = $"{(gpu ? "gpu" : "cpu")} +{DebugMemoryPressurePlan.Text(added)} in {pieces.ToString(CultureInfo.InvariantCulture)}"
            + $" {(gpu ? "steps" : "chunks")} ({timer.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)} ms)"
            + (stop is null ? string.Empty : "; stopped early: " + stop);
        var held = Describe(after.Usage, after.Limit);
        Log.Info($"Memory pressure: {summary}; {held}; App memory {DebugMemoryPressurePlan.Text(after.Usage)} level {after.Level}");
        return ("200 OK", $"{summary}\n" + (last is { } lastSample ? $"gpu: {lastSample}\n" : string.Empty)
            + $"Memory pressure: {held}\nApp memory: {DebugMemoryPressurePlan.Text(after.Usage)} of {DebugMemoryPressurePlan.Text(after.Limit)}"
            + $" · level {after.Level}\n");
    }

    // Under Gate. AllocZeroed commits the block; one byte written per 4 KiB page makes every page private and resident.
    private static unsafe void AllocateBlock(ulong bytes)
    {
        Blocks.EnsureCapacity(Blocks.Count + 1);
        var block = (byte*)NativeMemory.AllocZeroed((nuint)bytes);
        Blocks.Add((nint)block);
        for (nuint offset = 0; offset < (nuint)bytes; offset += 4096)
            block[offset] = 0xA5;
        Volatile.Write(ref _cpuBytes, Volatile.Read(ref _cpuBytes) + (long)bytes);
        Volatile.Write(ref _cpuBlocks, Blocks.Count);
    }

    /// <summary>Frees every block and the GPU device; an allocation in flight stops before its next chunk.</summary>
    internal static unsafe string Release(string reason)
    {
        Interlocked.Increment(ref _generation);
        nint[] blocks;
        DebugMemprobeGpu? gpu;
        ulong cpuBytes, gpuBytes;
        lock (Gate)
        {
            blocks = Blocks.ToArray();
            Blocks.Clear();
            gpu = _gpu;
            _gpu = null;
            cpuBytes = (ulong)Volatile.Read(ref _cpuBytes);
            gpuBytes = (ulong)Volatile.Read(ref _gpuBytes);
            Volatile.Write(ref _cpuBytes, 0);
            Volatile.Write(ref _gpuBytes, 0);
            Volatile.Write(ref _cpuBlocks, 0);
            _watch?.Dispose();
            _watch = null;
        }
        foreach (var block in blocks) NativeMemory.Free((void*)block);
        gpu?.Dispose();
        var line = $"released cpu {DebugMemoryPressurePlan.Text(cpuBytes)} in {blocks.Length.ToString(CultureInfo.InvariantCulture)} blocks"
            + $" · gpu {DebugMemoryPressurePlan.Text(gpuBytes)} ({reason})";
        Log.Info("Memory pressure: " + line);
        var (usage, limit, level) = Read();
        return $"{line}\nApp memory: {DebugMemoryPressurePlan.Text(usage)} of {DebugMemoryPressurePlan.Text(limit)} · level {level}\n";
    }

    // While anything is held: Bale's own growth (a page opened meanwhile) must not run the app into its limit. Under Gate,
    // so a release that emptied everything meanwhile (and disposed the watch) leaves no idle timer behind.
    private static void StartWatch()
    {
        lock (Gate)
            if (HeldBytes > 0) _watch ??= new Timer(static _ => Watch(), null, 500, 500);
    }

    private static void Watch()
    {
        try
        {
            var usage = MemoryManager.AppMemoryUsage;
            var limit = MemoryManager.AppMemoryUsageLimit;
            if (HeldBytes > 0 && DebugMemoryPressurePlan.MustShed(usage, limit))
                Release($"App memory {DebugMemoryPressurePlan.Text(usage)} came within {DebugMemoryPressurePlan.ShedBytes / DebugMemoryPressurePlan.MiB} MiB"
                    + $" of the {DebugMemoryPressurePlan.Text(limit)} limit");
        }
        catch (Exception ex)
        {
            // A Timer callback that throws ends the process.
            Log.Info($"Memory pressure: watch failed hr={Hr(ex.HResult)}");
        }
    }

    /// <summary>From the debug server's start: every level/limit event in the log, whether or not pressure is held.</summary>
    internal static void WatchPlatform()
    {
        if (Interlocked.Exchange(ref _subscribed, 1) != 0) return;
        try
        {
            MemoryManager.AppMemoryUsageIncreased += OnUsageIncreased;
            MemoryManager.AppMemoryUsageDecreased += OnUsageDecreased;
            MemoryManager.AppMemoryUsageLimitChanging += OnLimitChanging;
            var (usage, limit, level) = Read();
            Log.Info($"Memory events: watching level and limit; now level {level} at {DebugMemoryPressurePlan.Text(usage)} of {DebugMemoryPressurePlan.Text(limit)}");
        }
        catch (Exception ex)
        {
            Log.Info($"Memory events: unavailable hr={Hr(ex.HResult)}");
        }
    }

    private static void OnUsageIncreased(object? sender, object args) => OnLevelChanged(increased: true);

    private static void OnUsageDecreased(object? sender, object args) => OnLevelChanged(increased: false);

    private static void OnLevelChanged(bool increased)
    {
        try
        {
            var level = MemoryManager.AppMemoryUsageLevel;
            var usage = MemoryManager.AppMemoryUsage;
            var limit = MemoryManager.AppMemoryUsageLimit;
            var detail = DebugMemoryPressurePlan.LevelEvent(increased, Level(level), usage, limit, HeldBytes);
            Events.Record(increased ? DebugMemoryEvent.Increased : DebugMemoryEvent.Decreased, detail, Environment.TickCount64);
            Log.Info("Memory event: " + detail);
            if (level == AppMemoryUsageLevel.OverLimit && HeldBytes > 0) Release("platform level OverLimit");
        }
        catch (Exception ex)
        {
            Log.Info($"Memory event: read failed hr={Hr(ex.HResult)}");
        }
    }

    private static void OnLimitChanging(object? sender, AppMemoryUsageLimitChangingEventArgs args)
    {
        try
        {
            var usage = MemoryManager.AppMemoryUsage;
            var detail = DebugMemoryPressurePlan.LimitEvent(args.OldLimit, args.NewLimit, Level(MemoryManager.AppMemoryUsageLevel), usage, HeldBytes);
            Events.Record(DebugMemoryEvent.LimitChanging, detail, Environment.TickCount64);
            Log.Info("Memory event: " + detail);
            // Raised just before the limit changes (e.g. going to the background): over the new limit the app is suspended or ended.
            if (HeldBytes > 0 && DebugMemoryPressurePlan.AboveCeiling(usage, args.NewLimit))
                Release($"limit changing to {DebugMemoryPressurePlan.Text(args.NewLimit)}");
        }
        catch (Exception ex)
        {
            Log.Info($"Memory event: read failed hr={Hr(ex.HResult)}");
        }
    }
}
#endif
