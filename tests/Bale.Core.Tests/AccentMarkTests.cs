using Bale.Core.Layout;

namespace Bale.Core.Tests;

public class AccentMarkTests
{
    // Expected colors from the approved mock generator, including its 20% accent-tinted surfaces.
    [Theory]
    [InlineData("#123", 0xFF646F7Au)]
    [InlineData("#112233", 0xFF646F7Au)]
    [InlineData("#212121", 0xFF6F6F6Fu)]
    [InlineData("#001050", 0xFF667096u)]
    [InlineData("#8a0011", 0xFFAD4C58u)]
    [InlineData("#fff", 0xFFFFFFFFu)]
    [InlineData("#2BB3E8", LayoutColors.Accent)]
    [InlineData(null, LayoutColors.Accent)]
    [InlineData("#12345678", LayoutColors.Accent)]
    [InlineData("#XYZ", LayoutColors.Accent)]
    [InlineData("112233", LayoutColors.Accent)]
    public void DerivesTheFirstPassingAccentMark(string? source, uint expected) =>
        Assert.Equal(expected, AccentMark.FromServerColor(source));
}
