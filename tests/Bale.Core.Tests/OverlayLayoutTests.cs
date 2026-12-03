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
    [InlineData(false, 12, 40)]
    [InlineData(true, 24, 78)]
    public void FloatingSurfaceShadowUsesSharedTokens(bool roku, double offset, double blur)
    {
        var tokens = roku ? new LayoutTokens(LayoutPlatform.Roku) : LayoutTokens.Xbox;
        Assert.Equal(offset, tokens.FloatingSurfaceShadowOffsetY);
        Assert.Equal(blur, tokens.FloatingSurfaceShadowBlur);
        Assert.Equal(0xFF000000u, LayoutColors.FloatingSurfaceShadow);
        Assert.Equal(0.50, LayoutColors.FloatingSurfaceShadowOpacity);
    }

    [Theory]
    [InlineData(1, 189)]
    [InlineData(2, 181)]
    [InlineData(3, 115)]
    public void ButtonsShareTheSpaceInsideTheCard(int count, double width) =>
        Assert.Equal(width, LayoutTokens.Xbox.DialogButtonWidth(count));

    [Fact]
    public void DetailMenuAnchorsToContentRightAndOpenerBottom()
    {
        var tokens = LayoutTokens.Xbox;
        var layout = OverlayMenuLayout.ForDetail(tokens, tokens.MenuPanelBottom, 5, hasHeader: true,
            dividerHeight: tokens.GapSmall);

        Assert.Equal(650, layout.Left);
        Assert.Equal(256, layout.Width);
        Assert.Equal(40, tokens.MenuRowHeight);
        Assert.Equal(0.40, LayoutTokens.MenuScrimOpacity);
        Assert.Equal(30.5, layout.Top);
        Assert.Equal(290.5, layout.Bottom);
        Assert.Equal(208, layout.RowsHeight);
        Assert.Equal(5, layout.WholeRows);
        Assert.False(layout.IsCapped);
    }

    [Theory]
    [InlineData(54, 100, 93, 163, 100)]
    [InlineData(813, 100, 93, 541, 100)]
    [InlineData(54, 470, 93, 163, 297)]
    [InlineData(54, 5, 93, 163, 27)]
    public void CardMenuUsesAvailableSideAndStaysInsideSafeHeight(double x, double y, double width, double left, double top)
    {
        var tokens = LayoutTokens.Xbox;
        var layout = OverlayMenuLayout.ForCard(tokens, x, y, width, 5);

        Assert.Equal(left, layout.Left);
        Assert.Equal(top, layout.Top);
        Assert.Equal(216, layout.Height);
        Assert.Equal(5, layout.WholeRows);
    }

    [Fact]
    public void LongCardMenuAddsTheCountHeaderAndCapsToSafeHeight()
    {
        var tokens = LayoutTokens.Xbox;
        var layout = OverlayMenuLayout.ForCard(tokens, 813, 350, 93, 20);

        Assert.True(layout.IsCapped);
        Assert.Equal(10, layout.WholeRows);
        Assert.Equal(420, layout.RowsHeight);
        Assert.Equal(41, layout.Top);
        Assert.Equal(tokens.SafeBottom, layout.Bottom);
    }

    [Fact]
    public void LongDetailListMovesTheWindowWithFocusAndKeepsHintsOnCutEdges()
    {
        var tokens = LayoutTokens.Xbox;
        var layout = OverlayMenuLayout.ForDetail(tokens, tokens.MenuPanelBottom, 14, hasHeader: true);

        Assert.True(layout.IsCapped);
        Assert.Equal(4, layout.WholeRows);
        Assert.Equal(58.5, layout.Top);
        Assert.Equal(290.5, layout.Bottom);
        Assert.Equal(180, layout.RowsHeight);
        Assert.Equal(new OverlayMenuViewport(0, 0, 180, false, true), layout.Viewport(tokens, 14, 0, 0));
        Assert.Equal(new OverlayMenuViewport(2, 60, 160, true, true), layout.Viewport(tokens, 14, 0, 4));
        Assert.Equal(new OverlayMenuViewport(3, 100, 160, true, true), layout.Viewport(tokens, 14, 2, 5));
        Assert.Equal(new OverlayMenuViewport(8, 300, 160, true, true), layout.Viewport(tokens, 14, 3, 10));
        Assert.Equal(new OverlayMenuViewport(10, 380, 180, true, false), layout.Viewport(tokens, 14, 8, 13));
        Assert.Equal(new OverlayMenuViewport(9, 340, 160, true, true), layout.Viewport(tokens, 14, 10, 9));
    }
}
