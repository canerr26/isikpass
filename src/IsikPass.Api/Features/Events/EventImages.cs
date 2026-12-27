using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Events;

public sealed record EventImageSaved(string ImageUrl);

// The photo shown on event cards and pages. Managers set it for their own club's events.
public sealed class EventImages(AppDb db, EventImageStore store)
{
    // Same visibility as the event: drafts only for their own club.
    public async Task<(Stream Content, string ContentType)> OpenAsync(int clubId, int eventId, CancellationToken ct)
    {
        var file = await db.Events
            .Where(e => e.Id == eventId && (e.Status != EventStatus.Draft || e.ClubId == clubId))
            .Select(e => e.ImageFile)
            .FirstOrDefaultAsync(ct);
        return (file is null ? null : store.Open(file)) ?? throw new NotFoundException("This event has no photo.");
    }

    public async Task<EventImageSaved> SaveAsync(int clubId, int eventId, IFormFile? image, CancellationToken ct)
    {
        var accepted = image is not null && await store.IsAcceptedAsync(image, ct);
        new FieldErrors().Check(accepted, "image", "Choose a JPG, PNG or WebP photo of at most 5 MB.").ThrowIfAny();
        var ev = await FindOwnedAsync(clubId, eventId, ct);

        var previous = ev.ImageFile;
        ev.ImageFile = await store.SaveAsync(image!, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            store.Delete(ev.ImageFile); // no orphan files when the save fails
            throw;
        }
        if (previous is not null) store.Delete(previous);
        return new(EventSummary.ImageUrlOf(ev.Id, ev.ImageFile)!);
    }

    public async Task DeleteAsync(int clubId, int eventId, CancellationToken ct)
    {
        var ev = await FindOwnedAsync(clubId, eventId, ct);
        if (ev.ImageFile is null) return;
        var previous = ev.ImageFile;
        ev.ImageFile = null;
        await db.SaveChangesAsync(ct);
        store.Delete(previous);
    }

    private async Task<Event> FindOwnedAsync(int clubId, int eventId, CancellationToken ct) =>
        await db.Events.FirstOrDefaultAsync(e => e.Id == eventId && e.ClubId == clubId, ct)
        ?? throw new NotFoundException("This event does not exist.");
}
