using Bale.Core.Layout;

namespace Bale.Core.Tests;

public class OverlayLayoutTests
{
    [Fact]
    public void DialogUsesSharedTokens()
    {
        var tokens = LayoutTokens.Xbox;
        Assert.Equal(426, tokens.DialogWidth);
        Assert.Equal(24, tokens.DialogPadding);
        Assert.Equal(16, tokens.DialogRadius);
        Assert.Equal(new LayoutText(20, 24), tokens.DialogTitle);
        Assert.Equal(0.62, LayoutTokens.DialogScrimOpacity);
        Assert.Equal(852, new LayoutTokens(LayoutPlatform.Roku).DialogWidth);
    }

    [Theory]
    [InlineData(1, 189)]
    [InlineData(2, 181)]
    [InlineData(3, 115)]
    public void ButtonsShareTheSpaceInsideTheCard(int count, double width) =>
        Assert.Equal(width, LayoutTokens.Xbox.DialogButtonWidth(count));
}
