#if DEBUG_SERVER
using System.Runtime.InteropServices;

namespace Bale.Xbox.Services;

/// <summary>Live requested Rust heap bytes, not CRT committed pages or GPU resources. Older DLLs report n/a.</summary>
internal static class DebugRustMemory
{
    internal static ulong? CoreBytes() => Read(bale_core_debug_heap_bytes);
    internal static ulong? GpuBytes() => Read(bale_gpu_debug_heap_bytes);

    internal static ulong? Read(Func<ulong> read)
    {
        try { return read(); }
        catch (DllNotFoundException) { return null; }
        catch (EntryPointNotFoundException) { return null; }
        catch (BadImageFormatException) { return null; }
    }

    [DllImport("bale_core", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong bale_core_debug_heap_bytes();
    [DllImport("bale_gpu.dll", ExactSpelling = true, CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong bale_gpu_debug_heap_bytes();
}
#endif
