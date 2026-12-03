using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class BadgePreviewTests
{
    [Theory]
    [InlineData("default", null)]
    [InlineData("4", 4d)]
    [InlineData("6.5", 6.5d)]
    [InlineData("10", 10d)]
    public void ParseValidMinimum(string input, double? expected)
    {
        Assert.True(BadgePreview.TryParseMinimum(input, out var minimum));
        Assert.Equal(expected, minimum);
    }

    [Theory]
    [InlineData("")]
    [InlineData("3.5")]
    [InlineData("10.5")]
    [InlineData("6.25")]
    [InlineData("6,5")]
    [InlineData("NaN")]
    [InlineData("5e0")]
    public void RejectInvalidMinimum(string input)
    {
        Assert.False(BadgePreview.TryParseMinimum(input, out _));
    }

    [Theory]
    [InlineData(4.5, null, 8)]
    [InlineData(4.5, 6.5, 6.5)]
    [InlineData(7, 4d, 7)]
    [InlineData(3, 2d, 4)]
    [InlineData(3, 12d, 10)]
    public void FontSizeUsesTheSelectedMinimum(double scaled, double? minimum, double expected)
    {
        Assert.Equal(expected, BadgePreview.FontSize(scaled, 8, minimum));
    }

    [Theory]
    [InlineData(4, 9.2, 1.6, 4.6)]
    [InlineData(7.5, 18, 3, 9)]
    [InlineData(10, 23, 4, 11.5)]
    public void PillFollowsFontAndArrangedHeight(double size, double height, double block, double radius)
    {
        Assert.Equal(size, BadgePreview.PillInlinePadding(size));
        Assert.Equal(block, BadgePreview.PillBlockPadding(size), precision: 8);
        Assert.Equal(radius, BadgePreview.PillCornerRadius(height));
        Assert.Equal(1, BadgePreview.PillBorderThickness);
    }
}
