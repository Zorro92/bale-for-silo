#if DEBUG_SERVER
using System.Globalization;

namespace Bale.Core.Layout;

/// <summary>Session-only poster badge preview measurements, in effective pixels.</summary>
public static class BadgePreview
{
    public const double PillBorderThickness = 1;
    private const double MinimumSize = 4;
    private const double MaximumSize = 10;

    public static bool TryParseMinimum(string value, out double? minimum)
    {
        minimum = null;
        if (value == "default")
            return true;

        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var size)
            || size is < (decimal)MinimumSize or > (decimal)MaximumSize
            || size * 2 != decimal.Truncate(size * 2))
            return false;

        minimum = (double)size;
        return true;
    }

    public static double FontSize(double scaledSize, double defaultMinimum, double? overrideMinimum) =>
        Math.Max(scaledSize, overrideMinimum is { } minimum ? Math.Clamp(minimum, MinimumSize, MaximumSize) : defaultMinimum);

    // First-party Pill preset (OverlayPresetStyles.pill). The radius uses the arranged height,
    // which includes the font's line metrics, padding and border.
    public static double PillInlinePadding(double fontSize) => fontSize;
    public static double PillBlockPadding(double fontSize) => 0.4 * fontSize;
    public static double PillCornerRadius(double badgeHeight) => badgeHeight / 2;
}
#endif
