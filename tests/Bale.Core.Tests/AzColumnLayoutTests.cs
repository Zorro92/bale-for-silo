using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class AzColumnLayoutTests
{
    [Fact]
    public void XboxTokensMatchReference()
    {
        var tokens = LayoutTokens.Xbox;
        Assert.Equal(866, tokens.AzColumnLeft);
        Assert.Equal(906, tokens.AzColumnLeft + tokens.AzColumnWidth);
        Assert.Equal(new LayoutBand(162.5, 513), tokens.AzColumnBand);
        Assert.Equal(705, tokens.AzScrimStart);
        Assert.Equal(14, tokens.AzChipRadius);
        Assert.Equal(new LayoutText(24, 28), tokens.AzHighlightText);
        Assert.Equal(new LayoutText(16, 20), tokens.AzAdjacentText);
        Assert.Equal(new LayoutText(12, 16), tokens.AzNearText);
        Assert.Equal(new LayoutText(10, 10), tokens.AzRestText);
    }

    [Theory]
    [InlineData(0, 180.75, 314)]
    [InlineData(1, 175.75, 324)]
    [InlineData(14, 172.75, 330)]
    [InlineData(27, 180.75, 314)]
    public void RowsStackAndCentreAtEveryMagnificationBoundary(int highlight, double top, double height)
    {
        var tokens = LayoutTokens.Xbox;
        var rows = AzColumnLayout.Rows(tokens, highlight);
        Assert.Equal(28, rows.Length);
        Assert.Equal(top, rows[0].Top);
        Assert.Equal(top + height, rows[^1].Top + rows[^1].Text.LineHeight);
        for (int index = 0; index < rows.Length; index++)
        {
            Assert.Equal(Math.Abs(index - highlight) switch
            {
                0 => tokens.AzHighlightText,
                1 => tokens.AzAdjacentText,
                2 => tokens.AzNearText,
                _ => tokens.AzRestText,
            }, rows[index].Text);

            if (index > 0)
                Assert.Equal(rows[index - 1].Top + rows[index - 1].Text.LineHeight, rows[index].Top);
        }
    }
}
