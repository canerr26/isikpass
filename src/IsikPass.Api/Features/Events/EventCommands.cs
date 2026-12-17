using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Events;

// Event changes by a club's manager. Events of other clubs look like they do not exist.
public sealed class EventCommands(AppDb db, Clock clock)
{
    public async Task<int> CreateAsync(int clubId, EventInput input, CancellationToken ct)
    {
        input.Validate(clock.Now);
        var ev = new Event { ClubId = clubId, Title = "", Location = "", Status = EventStatus.Draft };
        input.ApplyTo(ev);
        db.Events.Add(ev);
        await db.SaveChangesAsync(ct);
        return ev.Id;
    }

    public async Task UpdateAsync(int clubId, int eventId, EventInput input, CancellationToken ct)
    {
        var ev = await FindOwnedAsync(clubId, eventId, ct);
        input.Validate(clock.Now, ev);
        DomainException.ThrowIfNot(ev.Status != EventStatus.Cancelled, "Not possible", "A cancelled event cannot be changed.");
        DomainException.ThrowIfNot(input.Capacity >= ev.ReservedSeats, "Not possible",
            $"{ev.ReservedSeats} seats are already taken; capacity cannot go below that.");
        DomainException.ThrowIfNot(input.Price == ev.Price || ev.ReservedSeats == 0, "Not possible",
            "The price cannot change after students have registered.");
        input.ApplyTo(ev);

        // An earlier start also pulls in open payment deadlines (BR3).
        var pending = await db.Registrations
            .Where(r => r.EventId == eventId && r.Status == RegistrationStatus.PendingPayment && r.PaymentDeadline > ev.StartsAt)
            .ToListAsync(ct);
        pending.ForEach(r => r.PaymentDeadline = ev.StartsAt);

        // ReservedSeats is a concurrency token, so a seat taken meanwhile turns this into a 409, not a capacity below the seats taken.
        await db.SaveChangesAsync(ct);
    }

    public async Task PublishAsync(int clubId, int eventId, CancellationToken ct)
    {
        var ev = await FindOwnedAsync(clubId, eventId, ct);
        ev.Publish();
        await db.SaveChangesAsync(ct);
    }

    // Cancels the event and every active registration; their tickets stop working.
    public async Task CancelAsync(int clubId, int eventId, CancellationToken ct)
    {
        var ev = await FindOwnedAsync(clubId, eventId, ct);
        ev.Cancel();
        var registrations = await db.Registrations.WhereActive().Include(r => r.Ticket)
            .Where(r => r.EventId == eventId)
            .ToListAsync(ct);
        registrations.ForEach(r => r.CancelWithEvent());
        await db.SaveChangesAsync(ct);
    }

    private async Task<Event> FindOwnedAsync(int clubId, int eventId, CancellationToken ct) =>
        await db.Events.FirstOrDefaultAsync(e => e.Id == eventId && e.ClubId == clubId, ct)
        ?? throw new NotFoundException("This event does not exist.");
}
