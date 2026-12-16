using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Registrations;

// Gives back seats whose payment deadline passed without a payment (BR4).
public sealed class ReservationExpiry(AppDb db, Clock clock)
{
    public async Task<int> RunAsync(CancellationToken ct)
    {
        var now = clock.Now;
        var overdue = await db.Registrations.AsNoTracking()
            .Where(r => r.Status == RegistrationStatus.PendingPayment && r.PaymentDeadline <= now)
            .Select(r => new { r.Id, r.EventId })
            .ToListAsync(ct);

        var expired = 0;
        foreach (var r in overdue)
        {
            // Conditional, so a payment sent at the last second wins and keeps its seat.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var changed = await db.Registrations
                .Where(x => x.Id == r.Id && x.Status == RegistrationStatus.PendingPayment)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, RegistrationStatus.Expired), ct);
            if (changed == 1) await db.ReleaseSeatAsync(r.EventId, ct);
            await tx.CommitAsync(ct);
            expired += changed;
        }
        return expired;
    }
}
