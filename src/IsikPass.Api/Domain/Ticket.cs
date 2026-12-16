using System.Security.Cryptography;

namespace IsikPass.Api.Domain;

public sealed class Ticket
{
    public int Id { get; set; }
    public int RegistrationId { get; set; }
    public Registration Registration { get; set; } = null!;
    public required string Token { get; set; } // secret inside the QR, 256 bits
    public required string Code { get; set; }  // short code typed at the gate
    public TicketStatus Status { get; set; }
    public DateTime IssuedAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public int? UsedById { get; set; }

    public void Void() => Status = TicketStatus.Void;

    // 32 random bytes, URL-safe Base64.
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    // e.g. IP-7F3A-91C2
    public static string NewCode()
    {
        var hex = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
        return $"IP-{hex[..4]}-{hex[4..]}";
    }
}
