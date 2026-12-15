using System.Security.Cryptography;
using QRCoder;

public static class QrService
{
    // Tahmin edilemeyen, adreste sorunsuz kullanılan rastgele bilet kodu üretir.
    public static string NewCode()
    {
        var bytes = RandomNumberGenerator.GetBytes(16);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    // Koddan QR resmi (PNG) üretir.
    public static byte[] ToPng(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Kod boş olamaz.", nameof(code));

        var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(code, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(10);
    }
}