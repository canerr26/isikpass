using System.Security.Claims;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Http.HttpResults;

namespace IsikPass.Api.Features.Registrations;

public static class RegistrationEndpoints
{
    public static void MapRegistrationEndpoints(this RouteGroupBuilder api)
    {
        var student = api.MapGroup("/").RequireAuthorization(Policies.Student);
        student.MapPost("/events/{id:int}/registrations", Register);
        student.MapGet("/registrations/mine", (RegistrationService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.ListMineAsync(user.UserId(), ct));
        student.MapDelete("/registrations/{id:int}", async (int id, RegistrationService s, ClaimsPrincipal user, CancellationToken ct) =>
        {
            await s.CancelAsync(user.UserId(), id, ct);
            return TypedResults.NoContent();
        });

        api.MapGet("/manage/events/{id:int}/participants", (int id, RegistrationService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.ParticipantsAsync(user.ClubId(), id, ct)).RequireAuthorization(Policies.EventManager);
    }

    private static async Task<Created<RegistrationCreated>> Register(
        int id, RegisterForEventRequest? request, RegistrationService s, ClaimsPrincipal user, CancellationToken ct)
    {
        var created = await s.RegisterAsync(user.UserId(), id, request?.PaymentMethod, ct);
        return TypedResults.Created((string?)null, created);
    }
}
