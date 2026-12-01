using Bale.Core.Detail;

namespace Bale.Core.Tests;

public class DetailFocusScrollTests
{
    private const double Viewport = 540;

    [Theory]
    [InlineData(196)] // Cast & Crew.
    [InlineData(304)] // Poster rail with heading and both caption lines.
    [InlineData(486)] // Fills the title-safe band exactly.
    public void MeasuredSectionsCentreInsideTheTitleSafeBand(double height)
    {
        const double top = 1000;
        var target = DetailFocusScroll.Target(top, height, Viewport, 2000);
        Assert.Equal(Viewport / 2, top + height / 2 - target);
        Assert.True(top - target >= DetailFocusScroll.TitleSafeInset);
        Assert.True(top + height - target <= Viewport - DetailFocusScroll.TitleSafeInset);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(800)]
    public void TallSectionsKeepTheirHeadingAtTheTopSafeLine(double height)
    {
        const double top = 1000;
        var target = DetailFocusScroll.Target(top, height, Viewport, 2000);
        Assert.Equal(27, top - target);
    }

    [Fact]
    public void TheLastSectionStopsAtThePageEndWhoseBottomPaddingClearsTheSafeLine()
    {
        const double top = 1200;
        const double height = 270;
        const double maximum = top + height + 70 - Viewport;
        var target = DetailFocusScroll.Target(top, height, Viewport, maximum);
        Assert.Equal(maximum, target);
        Assert.True(top + height - target <= Viewport - DetailFocusScroll.TitleSafeInset);
    }

    [Fact]
    public void UnmeasuredSectionsUseTheTopSafeLineAndTargetsStayOnThePage()
    {
        Assert.Equal(973, DetailFocusScroll.Target(1000, 0, Viewport, 2000));
        Assert.Equal(973, DetailFocusScroll.Target(1000, 300, 0, 2000));
        Assert.Equal(0, DetailFocusScroll.Target(0, 300, Viewport, 2000));
        Assert.Equal(0, DetailFocusScroll.Target(1000, 300, Viewport, -10));
        Assert.Equal(2000, DetailFocusScroll.Target(3000, 300, Viewport, 2000));
    }
}
