#if DEBUG_SERVER
namespace Bale.Xbox.Services;

/// <summary>UI-thread read-out on existing weak registrations; never an additional artwork owner.</summary>
internal interface IDebugArtworkMemory
{
    long EstimatedDecodedBytes { get; }
}

internal static class DebugArtworkMemory
{
    // PixelWidth/Height describe the source, not XAML's decode-to-size backing. A registration or
    // a pending SetSourceAsync is not evidence of a decoded image; wait for ImageOpened.
    internal static long BitmapBytes(bool decoded, double sourceWidth, double sourceHeight,
        int decodeWidth, int decodeHeight, bool logical, double rasterScale, double renderWidth = 0, double renderHeight = 0)
    {
        if (!decoded || !Positive(sourceWidth) || !Positive(sourceHeight)) return 0;
        if (decodeWidth > 0 || decodeHeight > 0)
        {
            var scale = logical ? rasterScale : 1;
            if (!Positive(scale)) return 0;
            var width = decodeWidth > 0 ? decodeWidth * scale : sourceWidth * (decodeHeight * scale / sourceHeight);
            var height = decodeHeight > 0 ? decodeHeight * scale : sourceHeight * (decodeWidth * scale / sourceWidth);
            // XAML need not allocate upscaled pixels. Preserve the source aspect for a single decode dimension.
            return Pixels(Math.Min(sourceWidth, width), Math.Min(sourceHeight, height));
        }
        // No explicit decode size: use the realized element's physical render box, never the full source.
        if (!Positive(rasterScale) || !Positive(renderWidth) || !Positive(renderHeight)) return 0;
        return Pixels(Math.Min(sourceWidth, renderWidth * rasterScale), Math.Min(sourceHeight, renderHeight * rasterScale));
    }

    private static bool Positive(double value) => value > 0 && double.IsFinite(value);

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
