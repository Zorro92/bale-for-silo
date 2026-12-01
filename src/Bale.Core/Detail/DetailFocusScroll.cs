namespace Bale.Core.Detail;

/// <summary>Where a supporting section settles when focus enters it on Detail or Request Detail.</summary>
public static class DetailFocusScroll
{
    /// <summary>Microsoft's TV title-safe inset at the top and bottom of Bale's 960×540 layout (5%).</summary>
    public const double TitleSafeInset = 27;

    /// <summary>
    /// Centre the entire section, including its heading and captions (TVDetailFocusScroll.swift:76–82).
    /// A section taller than the safe band starts at the top safe line so the heading stays visible.
    /// Use the same top alignment until layout has measured both the section and the viewport.
    /// </summary>
    public static double Target(double sectionTop, double sectionHeight, double viewport, double maxOffset)
    {
        var topInset = sectionHeight > 0
            ? Math.Max(TitleSafeInset, (viewport - sectionHeight) / 2)
            : TitleSafeInset;
        return Math.Clamp(sectionTop - topInset, 0, Math.Max(0, maxOffset));
    }
}
