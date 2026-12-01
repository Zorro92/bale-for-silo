namespace Bale.Xbox.Services;

internal static class ArtworkDecodeSize
{
    // Use one decode dimension so XAML preserves aspect ratio. The source header is in physical
    // pixels; its ratio also fits a logical-pixel box (DecodePixelType.Logical applies the scale).
    internal static (int Width, int Height) Fit(uint sourceWidth, uint sourceHeight, int width, int height) =>
        sourceWidth == 0 || sourceHeight == 0 || height * (double)sourceWidth >= width * (double)sourceHeight
            ? (width, 0) : (0, height);
}
