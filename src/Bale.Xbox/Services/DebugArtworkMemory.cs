#if DEBUG_SERVER
namespace Bale.Xbox.Services;

/// <summary>UI-thread read-out on existing weak registrations; never an additional artwork owner.</summary>
internal interface IDebugArtworkMemory
{
    long EstimatedDecodedBytes { get; }
}

internal static class DebugArtworkMemory
{
    internal static long Pixels(double width, double height)
    {
        if (width <= 0 || height <= 0 || !double.IsFinite(width) || !double.IsFinite(height)) return 0;
        var bytes = Math.Ceiling(width) * Math.Ceiling(height) * 4;
        return bytes >= long.MaxValue ? long.MaxValue : (long)bytes;
    }

    internal static long Total(IEnumerable<WeakReference<IUiResource>> resources)
    {
        long total = 0;
        var seen = new HashSet<IUiResource>(ReferenceEqualityComparer.Instance);
        foreach (var reference in resources)
            if (reference.TryGetTarget(out var resource) && resource is IDebugArtworkMemory artwork && seen.Add(resource))
                total += Math.Min(long.MaxValue - total, Math.Max(0, artwork.EstimatedDecodedBytes));
        return total;
    }
}
#endif
