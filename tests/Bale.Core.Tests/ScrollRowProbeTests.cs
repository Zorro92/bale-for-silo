using Bale.Core.Browse;
using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class ScrollRowProbeTests
{
    private static readonly double Pitch = RailSlotLayout.HomePoster.Pitch;

    [Theory]
    [InlineData("0.5", 0.5)]
    [InlineData("-0.25", -0.25)]
    [InlineData("4", 4)]
    [InlineData("-4", -4)]
    public void ParsesCardsInRange(string text, double expected)
    {
        Assert.True(ScrollRowProbe.TryParseCards(text, out var cards));
        Assert.Equal(expected, cards);
    }

    [Theory]
    [InlineData("4.01")]
    [InlineData("-5")]
    [InlineData("NaN")]
    [InlineData("half")]
    [InlineData("")]
    [InlineData(null)]
    public void RejectsCardsOutOfRange(string? text) => Assert.False(ScrollRowProbe.TryParseCards(text, out _));

    [Theory]
    [InlineData("1", true)]
    [InlineData("60", true)]
    [InlineData("10.5", true)]
    [InlineData("0.5", false)]
    [InlineData("61", false)]
    [InlineData("-3", false)]
    public void ParsesSlowSeconds(string text, bool valid) => Assert.Equal(valid, ScrollRowProbe.TryParseSlowSeconds(text, out _));

    [Fact]
    public void TargetMovesByPitches()
    {
        Assert.Equal(2 * Pitch + Pitch / 2, ScrollRowProbe.Target(2 * Pitch, 0.5, Pitch, 10 * Pitch));
        Assert.Equal(2 * Pitch - Pitch / 4, ScrollRowProbe.Target(2 * Pitch, -0.25, Pitch, 10 * Pitch));
    }

    [Fact]
    public void TargetClampsToScrollRange()
    {
        Assert.Equal(0, ScrollRowProbe.Target(0, -0.5, Pitch, 10 * Pitch));
        Assert.Equal(3 * Pitch, ScrollRowProbe.Target(3 * Pitch, 0.5, Pitch, 3 * Pitch));
        Assert.Equal(0, ScrollRowProbe.Target(0, 1, Pitch, -1));
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(10, 200)]
    [InlineData(60, 1200)]
    public void StepsEvery50Milliseconds(double seconds, int steps) => Assert.Equal(steps, ScrollRowProbe.StepCount(seconds));

    [Fact]
    public void SlowWalkEndsExactlyOnePitchOn()
    {
        var steps = ScrollRowProbe.StepCount(10);
        var start = Pitch;
        Assert.Equal(start, ScrollRowProbe.SlowOffset(start, Pitch, 10 * Pitch, 0, steps));
        Assert.Equal(start + Pitch / 2, ScrollRowProbe.SlowOffset(start, Pitch, 10 * Pitch, steps / 2, steps), 6);
        Assert.Equal(start + Pitch, ScrollRowProbe.SlowOffset(start, Pitch, 10 * Pitch, steps, steps));
        Assert.Equal(start + Pitch, ScrollRowProbe.SlowOffset(start, Pitch, 10 * Pitch, steps + 5, steps));

        var previous = start;
        for (var step = 1; step <= steps; step++)
        {
            var offset = ScrollRowProbe.SlowOffset(start, Pitch, 10 * Pitch, step, steps);
            Assert.True(offset > previous);
            Assert.True(offset - previous <= Pitch / steps + 1e-9);
            previous = offset;
        }
    }

    [Fact]
    public void SlowWalkStopsAtRowEnd() =>
        Assert.Equal(2.5 * Pitch, ScrollRowProbe.SlowOffset(2 * Pitch, Pitch, 2.5 * Pitch, 20, 20));

    [Fact]
    public void StepFollowsElapsedTime()
    {
        Assert.Equal(0, ScrollRowProbe.StepAt(TimeSpan.Zero, 10, 200));
        Assert.Equal(100, ScrollRowProbe.StepAt(TimeSpan.FromSeconds(5), 10, 200));
        Assert.Equal(200, ScrollRowProbe.StepAt(TimeSpan.FromSeconds(11), 10, 200));
    }

    [Fact]
    public void ReportsOffsetInCards()
    {
        Assert.Equal(1.5, ScrollRowProbe.InCards(1.5 * Pitch, Pitch), 6);
        Assert.Equal("0.5", ScrollRowProbe.Number(0.5));
        Assert.Equal("108.5", ScrollRowProbe.Number(108.5));
    }
}
