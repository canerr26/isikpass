using System.Security.Cryptography;
using QRCoder;

public static class QrService
{
    // QR'ın içine giren 256 bit (32 bayt) gizli değer. Tahmin edilemez, adreste sorunsuz kullanılır.
    public static string NewToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    // Kapıda elle yazılan kısa bilet kodu. Örnek: IP-7F3A-91C2
    public static string NewCode()
    {
        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)); // 8 büyük harf/rakam
        return $"IP-{hex.Substring(0, 4)}-{hex.Substring(4, 4)}";
    }

    // Tokendan QR resmi (PNG) üretir.
    public static byte[] ToPng(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new ArgumentException("Token boş olamaz.", nameof(token));

        var generator = new QRCodeGenerator();
        var data = generator.CreateQrCode(token, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(10);
    }
}