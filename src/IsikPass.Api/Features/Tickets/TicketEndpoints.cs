using System.Security.Claims;
using IsikPass.Api.Web;

namespace IsikPass.Api.Features.Tickets;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this RouteGroupBuilder api)
    {
        var tickets = api.MapGroup("/tickets/{id:int}").RequireAuthorization(Policies.Student);
        tickets.MapGet("/", (int id, TicketService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.GetAsync(user.UserId(), id, ct));
        tickets.MapGet("/qr.png", async (int id, TicketService s, ClaimsPrincipal user, HttpResponse response, CancellationToken ct) =>
        {
            var png = await s.QrPngAsync(user.UserId(), id, ct);
            response.Headers.CacheControl = "private, no-store"; // the image is the ticket itself
            return TypedResults.File(png, "image/png");
        });

        api.MapPost("/events/{id:int}/validate", (int id, ValidateRequest request, GateService g, ClaimsPrincipal user, CancellationToken ct) =>
            g.ValidateAsync(user.ClubId(), user.UserId(), id, request.TokenOrCode, ct)).RequireAuthorization(Policies.EventManager);
    }
}
