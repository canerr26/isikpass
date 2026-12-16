using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Tickets;

// Gives a confirmed registration its ticket (FR14). Saving is up to the caller.
public sealed class TicketIssuer(AppDb db, Clock clock)
{
    public async Task IssueAsync(Registration registration, CancellationToken ct)
    {
        if (registration.Ticket is not null) return;

        string code;
        do code = Ticket.NewCode();
        while (await db.Tickets.AnyAsync(t => t.Code == code, ct));

        registration.Ticket = new Ticket
        {
            Token = Ticket.NewToken(),
            Code = code,
            Status = TicketStatus.Active,
            IssuedAt = clock.Now
        };
    }
}
