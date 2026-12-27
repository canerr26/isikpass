using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Admin;

// System-wide numbers and every club's events, drafts and past ones included.
public sealed class AdminOverview(AppDb db, Clock clock, EventCommands events)
{
    public async Task<AdminStats> StatsAsync(CancellationToken ct)
    {
        var now = clock.Now;
        return new AdminStats(
            await db.Users.CountAsync(u => u.Role == Role.Student, ct),
            await db.Users.CountAsync(u => u.Role == Role.EventManager, ct),
            await db.Clubs.CountAsync(ct),
            await db.Events.CountAsync(e => e.Status == EventStatus.Published && e.StartsAt > now, ct),
            await db.Events.CountAsync(e => e.Status == EventStatus.Draft, ct),
            await db.Registrations.WhereActive().CountAsync(ct),
            await db.Registrations.CountAsync(r => r.Status == RegistrationStatus.PaymentSubmitted, ct),
            await db.Tickets.CountAsync(t => t.Status == TicketStatus.Used, ct),
            await db.Reviews.CountAsync(ct));
    }

    public async Task<List<EventSummary>> EventsAsync(EventStatus? status, CancellationToken ct)
    {
        var now = clock.Now;
        var list = await db.Events.AsNoTracking().Include(e => e.Club)
            .Where(e => status == null || e.Status == status)
            .OrderByDescending(e => e.StartsAt)
            .ToListAsync(ct);
        return list.Select(e => EventSummary.From(e, now)).ToList();
    }

    // Same rules as a manager's cancel, applied on behalf of the event's own club.
    public async Task CancelEventAsync(int eventId, CancellationToken ct)
    {
        var clubId = await db.Events.Where(e => e.Id == eventId).Select(e => (int?)e.ClubId).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("This event does not exist.");
        await events.CancelAsync(clubId, eventId, ct);
    }
}
