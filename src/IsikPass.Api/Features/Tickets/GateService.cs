using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Tickets;

// Checks tickets at the door. Every scan is logged.
public sealed class GateService(AppDb db, Clock clock)
{
    private const int MaxLoggedInput = 100;

    public async Task<ValidationResult> ValidateAsync(int clubId, int managerId, int eventId, string? tokenOrCode, CancellationToken ct)
    {
        if (!await db.Events.AnyAsync(e => e.Id == eventId && e.ClubId == clubId, ct))
            throw new NotFoundException("This event does not exist.");

        var input = (tokenOrCode ?? "").Trim();
        var (ticketId, loggedInput, result) = await CheckAsync(eventId, managerId, input, ct);
        db.ScanLogs.Add(new ScanLog
        {
            EventId = eventId,
            TicketId = ticketId,
            ScannedById = managerId,
            ScannedAt = clock.Now,
            Result = result.Result,
            RawInput = loggedInput.Length > MaxLoggedInput ? loggedInput[..MaxLoggedInput] : loggedInput
        });
        await db.SaveChangesAsync(ct);
        return result;
    }

    // The logged input never holds a ticket's secret QR token: a token scan is logged as its ticket code.
    private async Task<(int? TicketId, string LoggedInput, ValidationResult Result)> CheckAsync(
        int eventId, int managerId, string input, CancellationToken ct)
    {
        var invalid = new ValidationResult(ScanResult.Invalid);
        if (input.Length == 0) return (null, input, invalid);

        // QR token must match exactly; the typed code ignores case.
        var code = input.ToUpperInvariant();
        var ticket = await db.Tickets.AsNoTracking()
            .Where(t => t.Token == input || t.Code == code)
            .Select(t => new { t.Id, t.Code, t.Status, t.Registration.EventId, t.Registration.User.FullName, t.Registration.User.StudentNumber })
            .FirstOrDefaultAsync(ct);
        var logged = ticket is null || ticket.Code == code ? input : "QR " + ticket.Code;
        // Unknown, another event's (FR27) or void tickets are all simply invalid.
        if (ticket is null || ticket.EventId != eventId || ticket.Status == TicketStatus.Void) return (ticket?.Id, logged, invalid);

        // One conditional update, so two gates scanning the same ticket cannot both let it in (FR26).
        var now = clock.Now;
        var admitted = await db.Tickets
            .Where(t => t.Id == ticket.Id && t.Status == TicketStatus.Active)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, TicketStatus.Used)
                .SetProperty(t => t.UsedAt, now)
                .SetProperty(t => t.UsedById, managerId), ct) == 1;
        if (admitted) return (ticket.Id, logged, new(ScanResult.Valid, ticket.FullName, ticket.StudentNumber));

        var current = await db.Tickets.AsNoTracking().Where(t => t.Id == ticket.Id)
            .Select(t => new { t.Status, t.UsedAt }).SingleAsync(ct);
        return current.Status == TicketStatus.Used
            ? (ticket.Id, logged, new(ScanResult.AlreadyUsed, ticket.FullName, ticket.StudentNumber, current.UsedAt))
            : (ticket.Id, logged, invalid);
    }
}
