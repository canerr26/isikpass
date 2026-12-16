using Microsoft.EntityFrameworkCore;

public static class TicketService
{
    // Prepares a new ticket (token + unique short code). The caller saves it.
    public static async Task<Ticket> CreateAsync(AppDb db, int registrationId, int eventId)
    {
        string code;
        do
        {
            code = QrService.NewCode();
        }
        while (await db.Tickets.AnyAsync(t => t.Code == code));

        return new Ticket
        {
            RegistrationId = registrationId,
            EventId = eventId,
            Token = QrService.NewToken(),
            Code = code
        };
    }

    // Decides at the gate whether the ticket passes. Contract: VALID, ALREADY_USED or INVALID.
    // tokenOrCode: the 256-bit token read from the QR, or the short code typed by hand (case does not matter).
    public static async Task<ValidateResult> ValidateAsync(AppDb db, int eventId, string? tokenOrCode)
    {
        var input = (tokenOrCode ?? "").Trim();
        if (input.Length == 0)
            return new ValidateResult(ValidateResults.Invalid);

        var code = input.ToUpperInvariant();
        var ticket = await db.Tickets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == input || t.Code == code);

        // Unknown, void or other-event ticket: invalid.
        if (ticket is null || ticket.EventId != eventId || ticket.Status == TicketStatus.Void)
            return new ValidateResult(ValidateResults.Invalid);

        var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Id == ticket.RegistrationId);

        // In a single query: the ticket becomes Used only if it is still Active.
        // Even if two people scan at the same time, only one of them can change the row.
        var now = DateTime.Now;
        var changed = await db.Tickets
            .Where(t => t.Id == ticket.Id && t.Status == TicketStatus.Active)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Status, TicketStatus.Used)
                .SetProperty(t => t.UsedAt, (DateTime?)now));

        if (changed == 1)
            return new ValidateResult(ValidateResults.Valid, reg.StudentName, reg.StudentNumber);

        var firstUsedAt = await db.Tickets.AsNoTracking()
            .Where(t => t.Id == ticket.Id)
            .Select(t => t.UsedAt)
            .FirstAsync();
        return new ValidateResult(ValidateResults.AlreadyUsed, reg.StudentName, reg.StudentNumber, firstUsedAt);
    }
}