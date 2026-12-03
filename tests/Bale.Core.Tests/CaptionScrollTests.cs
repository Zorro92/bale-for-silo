using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class CaptionScrollTests
{
    [Fact]
    public void FittingTitlesAndUnmeasuredBoxesDoNotScroll()
    {
        Assert.Null(CaptionScroll.Measure(80, 100));
        Assert.Null(CaptionScroll.Measure(100, 100));
        Assert.Null(CaptionScroll.Measure(100, 0));
        Assert.Null(CaptionScroll.Measure(double.NaN, 100));
    }

    [Fact]
    public void MovesAtConstantSpeedRestsAtTheEndAndLoopsThroughOneGap()
    {
        var motion = Assert.IsType<CaptionScroll.Motion>(CaptionScroll.Measure(134, 104));
        Assert.Equal(30, motion.Overflow);
        Assert.Equal(150, motion.RepeatOffset);
        Assert.Equal(TimeSpan.FromSeconds(1), CaptionScroll.StartDelay);
        Assert.Equal(TimeSpan.FromSeconds(1), motion.AtEnd);
        Assert.Equal(TimeSpan.FromSeconds(2), motion.AfterRest);
        Assert.Equal(TimeSpan.FromSeconds(6), motion.Duration);
        Assert.Equal(16, CaptionScroll.Gap);
        Assert.Equal(4, CaptionScroll.Fade);
    }
}
