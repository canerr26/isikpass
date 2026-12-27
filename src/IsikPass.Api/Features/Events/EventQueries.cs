using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Events;

public sealed class EventQueries(AppDb db, Clock clock)
{
    public const int PageSize = 20;

    // Upcoming published events, filtered and paged.
    public async Task<Paged<EventSummary>> ListAsync(EventFilter filter, CancellationToken ct)
    {
        var now = clock.Now;
        var query = db.Events.Where(e => e.Status == EventStatus.Published && e.StartsAt > now);

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var pattern = $"%{EscapeLike(filter.Q.Trim())}%";
            query = query.Where(e => EF.Functions.Like(e.Title, pattern, "\\") || EF.Functions.Like(e.Description, pattern, "\\"));
        }
        if (filter.ClubId is int clubId) query = query.Where(e => e.ClubId == clubId);
        if (filter.MinPrice is decimal min) query = query.Where(e => e.Price >= min);
        if (filter.MaxPrice is decimal max) query = query.Where(e => e.Price <= max);
        if (filter.From is DateOnly from)
        {
            var start = clock.StartOfDayUtc(from);
            query = query.Where(e => e.StartsAt >= start);
        }
        if (filter.To is DateOnly to)
        {
            var end = clock.StartOfDayUtc(to.AddDays(1));
            query = query.Where(e => e.StartsAt < end);
        }

        var page = Math.Max(filter.Page ?? 1, 1);
        var total = await query.CountAsync(ct);
        var events = await query.Include(e => e.Club)
            .OrderBy(e => e.StartsAt).ThenBy(e => e.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync(ct);
        return new(events.Select(e => EventSummary.From(e, now)).ToList(), page, PageSize, total);
    }

    // Drafts are visible only to the managers of their club.
    public async Task<EventDetail> GetAsync(int eventId, int userId, int clubId, CancellationToken ct)
    {
        var ev = await db.Events.Include(e => e.Club).AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId && (e.Status != EventStatus.Draft || e.ClubId == clubId), ct)
            ?? throw new NotFoundException("This event does not exist.");

        var mine = await db.Registrations.WhereActive()
            .Where(r => r.EventId == eventId && r.UserId == userId)
            .Select(r => new MyRegistration(r.Id, r.Status))
            .FirstOrDefaultAsync(ct);
        return new EventDetail(ev, clock.Now, mine);
    }

    // The stored values of an event, so the manager's form can be filled for editing.
    public async Task<EventInput> GetForEditAsync(int clubId, int eventId, CancellationToken ct) =>
        await db.Events.AsNoTracking()
            .Where(e => e.Id == eventId && e.ClubId == clubId)
            .Select(e => new EventInput(e.Title, e.Description, e.Location, e.StartsAt, e.RegistrationDeadline,
                e.Price, e.Capacity, e.PaymentWindowHours, e.PaymentInstructions))
            .FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("This event does not exist.");

    // A club's events; the gate page asks only for published ones.
    public async Task<List<EventSummary>> ForClubAsync(int clubId, bool publishedOnly, CancellationToken ct)
    {
        var now = clock.Now;
        var events = await db.Events.Include(e => e.Club).AsNoTracking()
            .Where(e => e.ClubId == clubId && (!publishedOnly || e.Status == EventStatus.Published))
            .OrderBy(e => e.StartsAt)
            .ToListAsync(ct);
        return events.Select(e => EventSummary.From(e, now)).ToList();
    }

    private static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
