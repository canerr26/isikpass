using Microsoft.EntityFrameworkCore;

public static class TicketService
{
    // Yeni bilet hazırlar (token + benzersiz kısa kod). Kaydetmeyi çağıran yapar.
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

    // Kapıda biletin geçip geçmediğine karar verir. Sözleşme: VALID, ALREADY_USED ya da INVALID.
    // tokenOrCode: QR'dan okunan 256 bit token ya da elle yazılan kısa kod (büyük/küçük harf fark etmez).
    public static async Task<ValidateResult> ValidateAsync(AppDb db, int eventId, string? tokenOrCode)
    {
        var input = (tokenOrCode ?? "").Trim();
        if (input.Length == 0)
            return new ValidateResult(ValidateResults.Invalid);

        var code = input.ToUpperInvariant();
        var ticket = await db.Tickets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Token == input || t.Code == code);

        // Tanınmayan, iptal edilmiş ya da başka etkinliğe ait bilet: geçersiz.
        if (ticket is null || ticket.EventId != eventId || ticket.Status == TicketStatus.Void)
            return new ValidateResult(ValidateResults.Invalid);

        var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Id == ticket.RegistrationId);

        // Tek sorguyla: bilet sadece hâlâ Active ise Used olur.
        // İki kişi aynı anda okutsa bile yalnızca biri 1 satır değiştirebilir.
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