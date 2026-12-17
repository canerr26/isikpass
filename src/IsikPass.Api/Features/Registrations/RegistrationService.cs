using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Tickets;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Registrations;

public sealed class RegistrationService(AppDb db, Clock clock, TicketIssuer tickets)
{
    private const string AlreadyRegistered = "Already registered";
    private const string AlreadyRegisteredDetail = "You already have a registration for this event.";

    public async Task<RegistrationCreated> RegisterAsync(int userId, int eventId, PaymentMethod? method, CancellationToken ct)
    {
        var now = clock.Now;
        var ev = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId && e.Status != EventStatus.Draft, ct)
            ?? throw new NotFoundException("This event does not exist.");
        DomainException.ThrowIfNot(ev.IsRegistrationOpen(now), "Registration closed", "Registration for this event is closed.");
        DomainException.ThrowIfNot(!await HasActiveAsync(userId, eventId, ct), AlreadyRegistered, AlreadyRegisteredDetail);

        // Seat, registration and ticket are written together or not at all.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        DomainException.ThrowIfNot(await db.TryReserveSeatAsync(eventId, ct), "Event full", "This event has no free seats left.");

        var registration = Registration.Create(ev, userId, method, now);
        db.Registrations.Add(registration);
        await SaveNewAsync(ct);
        registration.AssignPaymentCode();
        if (registration.Status == RegistrationStatus.Confirmed) await tickets.IssueAsync(registration, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(registration.Id, registration.Status, registration.PaymentCode, registration.PaymentDeadline);
    }

    public async Task<List<RegistrationView>> ListMineAsync(int userId, CancellationToken ct)
    {
        var registrations = await db.Registrations.AsNoTracking()
            .Include(r => r.Event).ThenInclude(e => e.Club)
            .Include(r => r.Payments)
            .Include(r => r.Ticket)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .ToListAsync(ct);
        return registrations.Select(RegistrationView.From).ToList();
    }

    public async Task CancelAsync(int userId, int registrationId, CancellationToken ct)
    {
        var registration = await db.Registrations.Include(r => r.Event).Include(r => r.Ticket)
            .FirstOrDefaultAsync(r => r.Id == registrationId && r.UserId == userId, ct)
            ?? throw new NotFoundException("Registration not found.");
        registration.Cancel(clock.Now);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        await db.ReleaseSeatAsync(registration.EventId, ct);
        await tx.CommitAsync(ct);
    }

    // Everyone holding or waiting for a seat, for the club's manager.
    public async Task<ParticipantList> ParticipantsAsync(int clubId, int eventId, CancellationToken ct)
    {
        var ev = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId && e.ClubId == clubId, ct)
            ?? throw new NotFoundException("This event does not exist.");
        var rows = await db.Registrations.AsNoTracking().WhereActive()
            .Where(r => r.EventId == eventId)
            .OrderBy(r => r.User.FullName)
            .Select(r => new Participant(r.Id, r.User.FullName, r.User.StudentNumber, r.User.Email, r.Status,
                r.Ticket!.Code, (TicketStatus?)r.Ticket.Status, r.Ticket.UsedAt))
            .ToListAsync(ct);
        return new(ev.Id, ev.Title, rows.Count, rows.Count(p => p.UsedAt != null), rows);
    }

    private Task<bool> HasActiveAsync(int userId, int eventId, CancellationToken ct) =>
        db.Registrations.WhereActive().AnyAsync(r => r.EventId == eventId && r.UserId == userId, ct);

    // A parallel request may win the race past the check above; the unique index catches it.
    private async Task SaveNewAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.IsUniqueViolation())
        {
            throw new DomainException(AlreadyRegistered, AlreadyRegisteredDetail);
        }
    }
}
