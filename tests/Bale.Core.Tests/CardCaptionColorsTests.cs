using Bale.Core.Layout;

namespace Bale.Core.Tests;

public sealed class CardCaptionColorsTests
{
    [Theory]
    [InlineData(false, 0xFFC8CCD2u)]
    [InlineData(true, 0xFFFFFFFFu)]
    public void LandingCaptionUsesTheFocusPalette(bool focused, uint expected)
    {
        Assert.Equal(expected, LayoutColors.CardCaption(focused));
    }
}
