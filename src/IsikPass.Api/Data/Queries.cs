using IsikPass.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Data;

// Query and update building blocks shared by several features.
public static class Queries
{
    // Same rule as Registration.IsActive, in a form the database understands.
    public static IQueryable<Registration> WhereActive(this IQueryable<Registration> query) =>
        query.Where(r => r.Status == RegistrationStatus.PendingPayment
            || r.Status == RegistrationStatus.PaymentSubmitted
            || r.Status == RegistrationStatus.Confirmed);

    // Takes a seat only if one is free, in a single statement, so parallel requests cannot oversell (BR2).
    public static async Task<bool> TryReserveSeatAsync(this AppDb db, int eventId, CancellationToken ct) =>
        await db.Events
            .Where(e => e.Id == eventId && e.ReservedSeats < e.Capacity)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReservedSeats, e => e.ReservedSeats + 1), ct) == 1;

    public static Task ReleaseSeatAsync(this AppDb db, int eventId, CancellationToken ct) =>
        db.Events
            .Where(e => e.Id == eventId && e.ReservedSeats > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReservedSeats, e => e.ReservedSeats - 1), ct);
}
