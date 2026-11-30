using Bale.Core.Settings;

namespace Bale.Core.Tests;

public class AboutLinksTests
{
    [Fact]
    public void PointAtTheOfficialRepository()
    {
        Assert.Equal("https://github.com/getbale/bale-for-silo/blob/main/PRIVACY.md", AboutLinks.PrivacyPolicyUrl);
        Assert.Equal("https://github.com/getbale/bale-for-silo", AboutLinks.SourceUrl);
    }

    [Fact]
    public void RendersTheQrCodeAsAPng()
    {
        var png = AboutLinks.QrPng(AboutLinks.SourceUrl);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, png[..8]);
        Assert.True(png.Length > 100);
    }
}
