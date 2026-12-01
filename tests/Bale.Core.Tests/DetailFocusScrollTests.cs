using Bale.Core.Detail;

namespace Bale.Core.Tests;

/// <summary>Detail's supporting-section entry anchor against Xbox's bottom title-safe line (Bale's 960×540 layout).</summary>
public class DetailFocusScrollTests
{
    private const double Viewport = 540;

    /// <summary>TvItemDetailScreen.kt's DetailSectionAnchorFraction: the section's top 18% down the screen.</summary>
    private static double Anchor(double top) => top - Viewport * 0.18;

    [Theory]
    [InlineData(1000, 196)] // Cast & Crew: heading, portraits, name and role.
    [InlineData(1000, 304)] // More Like This and collections: heading, posters and both caption lines.
    public void SectionsKeepTheirEntryAnchorWhenItClearsTheBottomSafeLine(double top, double height)
    {
        Assert.Equal(27, DetailFocusScroll.TitleSafeInset);
        Assert.Equal(Anchor(top), DetailFocusScroll.Target(top, height, Viewport, 2000, Anchor(top)));
        Assert.True(top + height - Anchor(top) <= Viewport - DetailFocusScroll.TitleSafeInset);
    }

    [Fact]
    public void ASectionThatWouldCrossTheBottomSafeLineMovesUpJustToIt()
    {
        const double top = 1000;
        const double height = 450;
        var target = DetailFocusScroll.Target(top, height, Viewport, 2000, Anchor(top));
        Assert.True(target > Anchor(top));
        Assert.Equal(513, top + height - target);
        // Its heading stays below the top title-safe line.
        Assert.True(top - target >= DetailFocusScroll.TitleSafeInset);
    }

    [Theory]
    [InlineData(500)] // Taller than the title-safe band: lifting its bottom would push the heading into the top inset.
    [InlineData(800)] // Tall Details.
    public void ASectionTallerThanTheSafeBandKeepsItsHeadingAtTheAnchor(double height) =>
        Assert.Equal(Anchor(1000), DetailFocusScroll.Target(1000, height, Viewport, 2000, Anchor(1000)));

    [Fact]
    public void TheLastSectionStopsAtThePageEndWhoseBottomPaddingClearsTheSafeLine()
    {
        // PageContent's 70 epx bottom padding leaves the last section's bottom at 470 epx at most.
        const double top = 1200;
        const double height = 270;
        const double maximum = top + height + 70 - Viewport;
        var target = DetailFocusScroll.Target(top, height, Viewport, maximum, Anchor(top));
        Assert.Equal(maximum, target);
        Assert.True(top + height - target <= Viewport - DetailFocusScroll.TitleSafeInset);
    }

    [Fact]
    public void AnUnmeasuredSectionKeepsTheAnchorAndTargetsStayOnThePage()
    {
        Assert.Equal(Anchor(1000), DetailFocusScroll.Target(1000, 0, Viewport, 2000, Anchor(1000)));
        Assert.Equal(Anchor(1000), DetailFocusScroll.Target(1000, 300, 0, 2000, Anchor(1000)));
        Assert.Equal(0, DetailFocusScroll.Target(0, 300, Viewport, -10, -100));
        Assert.Equal(2000, DetailFocusScroll.Target(3000, 300, Viewport, 2000, Anchor(3000)));
    }
}
