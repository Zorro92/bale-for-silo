using Bale.Xbox.Services;

namespace Bale.Core.Tests;

public class ArtworkDecodeSizeTests
{
    [Theory]
    [InlineData(4000u, 200u, 325, 0)]
    [InlineData(650u, 160u, 325, 0)]
    [InlineData(400u, 400u, 0, 80)]
    [InlineData(200u, 4000u, 0, 80)]
    [InlineData(1u, uint.MaxValue, 0, 80)]
    [InlineData(0u, 0u, 325, 0)]
    [InlineData(uint.MaxValue, 1u, 325, 0)]
    public void LogoDecodeFitsTheLogicalSlotWithoutChangingAspectRatio(uint width, uint height, int decodeWidth, int decodeHeight)
        => Assert.Equal((decodeWidth, decodeHeight), ArtworkDecodeSize.Fit(width, height, 325, 80));
}
