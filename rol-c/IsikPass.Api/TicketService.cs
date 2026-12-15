using Microsoft.EntityFrameworkCore;

public static class TicketService
{
    public static async Task<ValidateResult> ValidateAsync(AppDb db, string code, int? eventId)
    {
        if (string.IsNullOrWhiteSpace(code))
            return new ValidateResult("invalid", "Kod boş.", null, null, null);

        var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Code == code);
        if (ticket is null)
            return new ValidateResult("invalid", "Geçersiz bilet kodu.", null, null, null);

        var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Id == ticket.RegistrationId);
        var ev = await db.Events.AsNoTracking().FirstAsync(e => e.Id == ticket.EventId);

        if (eventId is not null && ticket.EventId != eventId)
            return new ValidateResult("wrong_event", "Bu bilet başka bir etkinliğe ait.", reg.StudentName, ev.Name, null);

        // Tek sorguyla: UsedAt sadece hâlâ boşsa doldur.
        // İki kişi aynı anda okutsa bile yalnızca biri 1 satır değiştirebilir.
        var now = DateTime.Now;
        var changed = await db.Tickets
            .Where(t => t.Id == ticket.Id && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, (DateTime?)now));

        if (changed == 1)
            return new ValidateResult("valid", "Giriş onaylandı.", reg.StudentName, ev.Name, now);

        var usedAt = await db.Tickets.AsNoTracking()
            .Where(t => t.Id == ticket.Id)
            .Select(t => t.UsedAt)
            .FirstAsync();
        return new ValidateResult("already_used", "Bu bilet daha önce kullanıldı.", reg.StudentName, ev.Name, usedAt);
    }
}