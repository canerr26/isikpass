using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace IsikPass.Api.Features.Tickets;

// A student's own tickets. Anyone else's ticket reads as 404.
public sealed class TicketService(AppDb db)
{
    public async Task<TicketView> GetAsync(int userId, int ticketId, CancellationToken ct) =>
        await Own(userId, ticketId)
            .Select(t => new TicketView(t.Id,
                new TicketHolder(t.Registration.User.FullName, t.Registration.User.StudentNumber),
                new TicketEvent(t.Registration.EventId, t.Registration.Event.Title, t.Registration.Event.Club.Name,
                    t.Registration.Event.StartsAt, t.Registration.Event.Location),
                t.Code, t.Status, t.UsedAt, t.IssuedAt))
            .FirstOrDefaultAsync(ct)
        ?? throw NotFound();

    // PNG of the secret token. Level Q still scans from a scratched or dim phone screen.
    public async Task<byte[]> QrPngAsync(int userId, int ticketId, CancellationToken ct)
    {
        var token = await Own(userId, ticketId)
            .Select(t => t.Token)
            .FirstOrDefaultAsync(ct)
            ?? throw NotFound();
        using var data = QRCodeGenerator.GenerateQrCode(token, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(10);
    }

    private IQueryable<Ticket> Own(int userId, int ticketId) =>
        db.Tickets.AsNoTracking().Where(t => t.Id == ticketId && t.Registration.UserId == userId);

    private static NotFoundException NotFound() => new("Ticket not found.");
}
