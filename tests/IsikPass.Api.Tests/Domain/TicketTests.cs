using IsikPass.Api.Domain;

namespace IsikPass.Api.Tests.Domain;

public class TicketTests
{
    [Fact]
    public void Token_has_256_bits_and_is_url_safe()
    {
        var token = Ticket.NewToken();
        Assert.Equal(43, token.Length); // 32 bytes in unpadded Base64
        Assert.Matches("^[A-Za-z0-9_-]+$", token);
    }

    [Fact]
    public void Tokens_are_unique() =>
        Assert.Equal(100, Enumerable.Range(0, 100).Select(_ => Ticket.NewToken()).Distinct().Count());

    [Fact]
    public void Code_has_readable_format() =>
        Assert.Matches("^IP-[0-9A-F]{4}-[0-9A-F]{4}$", Ticket.NewCode());
}
