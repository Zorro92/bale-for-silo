using System.Globalization;

namespace Bale.Core.Browse;

/// <summary>Card-relative web preset metrics, measured in effective pixels for the target card.</summary>
public readonly record struct CardOverlayMetrics(double Scale, double FontSize, double PaddingInline, double PaddingBlock,
    double Border, double Radius, double StackGap, double IconSize, double IconGap, int Weight, int Tracking,
    bool Uppercase, bool BoxShadow, bool TextShadow)
{
    public const double ReferenceWidth = 185;
    public double EdgeInset => 8 * Scale;
    public double StatusSize => 22 * Scale;
    public double Height => FontSize + 2 * (PaddingBlock + Border);
    public double StatusReserve => StatusSize + EdgeInset;

    // Plus Jakarta Sans, the bundled badge font (src/Bale.Xbox/Assets/Fonts/PlusJakartaSans.ttf), in font units from its
    // head, hhea and OS/2 tables (USE_TYPO_METRICS is set and typo = hhea); LayoutTokensTests reads the file and checks
    // them. The variable font's MVAR varies only the x-height and strikeout, so these hold for every weight.
    public const int JakartaUnitsPerEm = 1000;
    public const int JakartaAscentUnits = 1038;
    public const int JakartaDescentUnits = 222; // as a positive value
    public const int JakartaCapHeightUnits = 745;

    // ui-spec §2.3 rule 5, "caps centred": the label keeps its normal line box (ascent + descent) and is pulled into the
    // FontSize-tall text box by these margins, so the capitals' middle (half the cap height above the baseline) sits on
    // the box's middle. Negative: the line box is taller than the text box.
    public double TextMarginTop =>
        FontSize * (0.5 - (JakartaAscentUnits - JakartaCapHeightUnits / 2.0) / JakartaUnitsPerEm);
    public double TextMarginBottom =>
        FontSize * (1 - (double)(JakartaAscentUnits + JakartaDescentUnits) / JakartaUnitsPerEm) - TextMarginTop;

    private readonly record struct Preset(double Font, double Inline, double Block, double Border, double Radius, double Gap,
        double Icon, double IconGap, int Weight, int Tracking, bool BoxShadow = false, bool TextShadow = false);

    public static CardOverlayMetrics Measure(CardOverlayPreset preset, CardOverlayStyle? style, double cardWidth,
        bool wide, double referencePosterWidth, double rasterScale)
    {
        var source = preset switch
        {
            CardOverlayPreset.Minimal => new Preset(9, 4, 0, 0, 8, 2, 10, 4, 600, 100, TextShadow: true),
            CardOverlayPreset.Vibrant => new Preset(10, 8, 2, 0, 10, 4, 12, 4, 700, 25, BoxShadow: true),
            CardOverlayPreset.Pill => new Preset(10, 10, 4, 1, 0, 4, 12, 4, 600, 25),
            CardOverlayPreset.Square => new Preset(9, 6, 2, 0, 8, 2, 10, 4, 700, 100),
            CardOverlayPreset.Plate => new Preset(12, 7, 4, 1, 6, 4, 13, 5, 800, 25, BoxShadow: true),
            CardOverlayPreset.Band => new Preset(12.5, 0, 1, 0, 0, 7, 13, 3, 800, 0, TextShadow: true),
            _ => new Preset(10, 8, 2, 1, 0, 4, 11, 4, 600, 25),
        };
        var scale = (wide ? referencePosterWidth : cardWidth) / ReferenceWidth;
        var contentScale = scale * (style?.Size ?? 1);
        var font = source.Font * contentScale;
        var inline = source.Inline * contentScale;
        var block = source.Block * contentScale;
        var background = CardOverlayColor.Parse(style?.Background);
        var border = (style?.BorderWidth ?? source.Border) * scale;
        if (background is { A: > 0 } || style?.BorderWidth is > 0)
        {
            inline = Math.Max(inline, 0.6 * font);
            block = Math.Max(block, 0.2 * font);
        }
        if (border > 0) border = Math.Max(1, Math.Floor(border * rasterScale)) / rasterScale;
        var radius = style?.Shape switch
        {
            "pill" => 0, "rounded" => 6, "square" => 2, _ => source.Radius,
        } * scale;
        if (radius == 0 && (style?.Shape == "pill"
            || style?.Shape is null && preset is CardOverlayPreset.Classic or CardOverlayPreset.Pill))
            radius = (font + 2 * (block + border)) / 2;

        return new(scale, font, inline, block, border, radius, source.Gap * contentScale, source.Icon * contentScale,
            source.IconGap * contentScale, style?.Weight ?? source.Weight, source.Tracking, style?.Uppercase ?? true,
            style?.Shadow ?? source.BoxShadow, background is not { A: >= 128 }
                && (source.TextShadow || background is not null && style?.Shadow != false));
    }
}

public readonly record struct CardOverlayColor(byte R, byte G, byte B, byte A = 255)
{
    public static CardOverlayColor? Parse(string? hex) =>
        hex is { Length: 7 or 9 } && uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)
            ? hex.Length == 7 ? new((byte)(value >> 16), (byte)(value >> 8), (byte)value)
                : new((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value)
            : null;

    // CSS color-mix(in srgb, ...) interpolates the premultiplied channels.
    public CardOverlayColor Tint(CardOverlayColor accent, double share)
    {
        var sourceAlpha = A;
        var alpha = (1 - share) * sourceAlpha + share * accent.A;
        if (alpha <= 0) return default;
        byte Mix(byte source, byte tint) => (byte)Math.Round(((1 - share) * sourceAlpha * source + share * accent.A * tint) / alpha);
        return new(Mix(R, accent.R), Mix(G, accent.G), Mix(B, accent.B), (byte)Math.Round(alpha));
    }

    private double Luminance => 0.2126 * Linear(R) + 0.7152 * Linear(G) + 0.0722 * Linear(B);
    private static double Linear(byte value)
    {
        var channel = value / 255.0;
        return channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }
    public double Contrast(CardOverlayColor other) =>
        (Math.Max(Luminance, other.Luminance) + 0.05) / (Math.Min(Luminance, other.Luminance) + 0.05);
    public CardOverlayColor ReadableText => Contrast(new(0, 0, 0)) > Contrast(new(255, 255, 255))
        ? new(0, 0, 0) : new(255, 255, 255);
}
