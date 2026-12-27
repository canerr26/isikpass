using System.Security.Claims;
using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IsikPass.Api.Features.Admin;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        var admin = api.MapGroup("/admin").RequireAuthorization(Policies.Administrator);

        admin.MapGet("/stats", (AdminOverview o, CancellationToken ct) => o.StatsAsync(ct));
        admin.MapGet("/events", (EventStatus? status, AdminOverview o, CancellationToken ct) => o.EventsAsync(status, ct));
        admin.MapPost("/events/{id:int}/cancel", (int id, AdminOverview o, CancellationToken ct) =>
            o.CancelEventAsync(id, ct).ThenNoContent());

        admin.MapGet("/users", ([AsParameters] UserFilter filter, AdminUsers u, CancellationToken ct) => u.ListAsync(filter, ct));
        admin.MapPost("/users", CreateStaff);
        admin.MapPut("/users/{id:int}/role", (int id, ChangeRoleRequest request, AdminUsers u, ClaimsPrincipal user, CancellationToken ct) =>
            u.ChangeRoleAsync(user.UserId(), id, request, ct).ThenNoContent());

        admin.MapGet("/clubs", (AdminClubs c, CancellationToken ct) => c.ListAsync(ct));
        admin.MapPost("/clubs", CreateClub);
        admin.MapPut("/clubs/{id:int}", (int id, ClubInput input, AdminClubs c, CancellationToken ct) =>
            c.UpdateAsync(id, input, ct).ThenNoContent());
    }

    private static async Task<Created<UserCreated>> CreateStaff(NewStaffRequest request, AdminUsers u, CancellationToken ct) =>
        TypedResults.Created((string?)null, new UserCreated(await u.CreateStaffAsync(request, ct)));

    private static async Task<Created<ClubCreated>> CreateClub(ClubInput input, AdminClubs c, CancellationToken ct) =>
        TypedResults.Created((string?)null, new ClubCreated(await c.CreateAsync(input, ct)));
}
