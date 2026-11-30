using QRCoder;

namespace Bale.Core.Settings;

/// <summary>
/// Settings › Server › About › Privacy Policy (TvSettingsScreen.kt TvServerSettingsPane, TvPrivacyPolicyDialog): the
/// policy's address, shown as text and as a QR code for a phone, since the console has no reader for it.
/// </summary>
public static class PrivacyPolicy
{
    public const string Url = "https://github.com/getbale/bale-for-silo/blob/main/PRIVACY.md";

    /// <summary>Managed PNG bytes (DeviceLoginQrCode's renderer), decoded by the platform's image source.</summary>
    public static byte[] QrPng()
    {
        using var data = QRCodeGenerator.GenerateQrCode(Url, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        return png.GetGraphic(6);
    }
}
