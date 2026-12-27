using System.Security.Claims;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IsikPass.Api.Features.Events;

public static class EventEndpoints
{
    public static void MapEventEndpoints(this RouteGroupBuilder api)
    {
        var events = api.MapGroup("/events");
        events.MapGet("/", (EventQueries q, [AsParameters] EventFilter filter, CancellationToken ct) => q.ListAsync(filter, ct));
        events.MapGet("/{id:int}", (int id, EventQueries q, ClaimsPrincipal user, CancellationToken ct) =>
            q.GetAsync(id, user.UserId(), user.ClubId(), ct));
        events.MapGet("/mine", (EventQueries q, ClaimsPrincipal user, CancellationToken ct) =>
            q.ForClubAsync(user.ClubId(), publishedOnly: true, ct)).RequireAuthorization(Policies.EventManager);

        var manage = api.MapGroup("/manage/events").RequireAuthorization(Policies.EventManager);
        manage.MapGet("/", (EventQueries q, ClaimsPrincipal user, CancellationToken ct) =>
            q.ForClubAsync(user.ClubId(), publishedOnly: false, ct));
        manage.MapGet("/{id:int}", (int id, EventQueries q, ClaimsPrincipal user, CancellationToken ct) =>
            q.GetForEditAsync(user.ClubId(), id, ct));
        manage.MapPost("/", Create);
        manage.MapPut("/{id:int}", (int id, EventInput input, EventCommands c, ClaimsPrincipal user, CancellationToken ct) =>
            c.UpdateAsync(user.ClubId(), id, input, ct).ThenNoContent());
        manage.MapPost("/{id:int}/publish", (int id, EventCommands c, ClaimsPrincipal user, CancellationToken ct) =>
            c.PublishAsync(user.ClubId(), id, ct).ThenNoContent());
        manage.MapPost("/{id:int}/cancel", (int id, EventCommands c, ClaimsPrincipal user, CancellationToken ct) =>
            c.CancelAsync(user.ClubId(), id, ct).ThenNoContent());
    }

    private static async Task<Created<EventCreated>> Create(EventInput input, EventCommands c, ClaimsPrincipal user, CancellationToken ct)
    {
        var id = await c.CreateAsync(user.ClubId(), input, ct);
        return TypedResults.Created($"/api/events/{id}", new EventCreated(id));
    }
}
