using Bale.Core.Settings;

namespace Bale.Core.Tests;

public class PrivacyPolicyTests
{
    [Fact]
    public void PointsAtThePolicyInTheOfficialRepository() =>
        Assert.Equal("https://github.com/getbale/bale-for-silo/blob/main/PRIVACY.md", PrivacyPolicy.Url);

    [Fact]
    public void RendersTheQrCodeAsAPng()
    {
        var png = PrivacyPolicy.QrPng();
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.True(png.Length > 100);
    }
}
