namespace Bale.Core.Detail;

/// <summary>
/// Where a Detail supporting section (Cast, Collections, Trailers, More Like This, Details) settles when focus enters it.
/// TvItemDetailScreen.kt's detailBodySectionAnchor puts the section's top 18% down the screen; TVDetailFocusScroll
/// reveals complete sections. Keep the anchor, moving up only as far as a section that fits needs to keep its captions
/// out of Xbox's bottom title-safe inset. The series primary viewport never scrolls for this: it stays pinned at the
/// hero, whose series lift keeps the episode rail inside (SkylineDetailSeriesHeroInset).
/// </summary>
public static class DetailFocusScroll
{
    /// <summary>Microsoft's TV title-safe inset at the top and bottom of Bale's 960×540 layout (5%).</summary>
    public const double TitleSafeInset = 27;

    /// <summary>
    /// The page offset for a section at <paramref name="sectionTop"/> in content space whose height counts its cards'
    /// captions and its rail's padding. A section taller than the title-safe band keeps <paramref name="anchorOffset"/>,
    /// so its heading never moves into the top inset (tall Details); so does one layout has not measured yet.
    /// </summary>
    public static double Target(double sectionTop, double sectionHeight, double viewport, double maxOffset,
        double anchorOffset)
    {
        var target = anchorOffset;
        if (viewport > 0 && sectionHeight > 0 && sectionHeight <= viewport - 2 * TitleSafeInset)
            target = Math.Max(target, sectionTop + sectionHeight - (viewport - TitleSafeInset));
        return Math.Clamp(target, 0, Math.Max(0, maxOffset));
    }
}
