using QRCoder;

namespace Bale.Core.Settings;

/// <summary>
/// Settings › Server › About's links, shown as text and as a QR code for a phone, since the console has no reader for
/// them: the privacy policy (TvSettingsScreen.kt TvServerSettingsPane, TvPrivacyPolicyDialog) and the source code with
/// its licences, which the AGPL and the bundled components' licences ask Bale to point to (Bale only).
/// </summary>
public static class AboutLinks
{
    public const string PrivacyPolicyUrl = "https://github.com/getbale/bale-for-silo/blob/main/PRIVACY.md";
    public const string SourceUrl = "https://github.com/getbale/bale-for-silo";

    /// <summary>Managed PNG bytes (DeviceLoginQrCode's renderer), decoded by the platform's image source.</summary>
    public static byte[] QrPng(string url)
    {
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        return png.GetGraphic(6);
    }
}
