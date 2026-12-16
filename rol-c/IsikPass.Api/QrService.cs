using System.Security.Cryptography;
using QRCoder;

public static class QrService
{
    // The 256-bit (32-byte) secret value placed inside the QR. It cannot be guessed and is safe to use in a URL.
    public static string NewToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    // Short ticket code typed by hand at the gate. Example: IP-7F3A-91C2
    public static string NewCode()
    {
        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)); // 8 uppercase letters/digits
        return $"IP-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}";
    }

    // Creates the QR image (PNG) from the token.
    public static byte[] ToPng(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ArgumentException("Token cannot be empty.", nameof(token));

        var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(token, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(10);
    }
}