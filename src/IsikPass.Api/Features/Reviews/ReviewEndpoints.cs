using System.Security.Claims;
using IsikPass.Api.Web;

namespace IsikPass.Api.Features.Reviews;

public static class ReviewEndpoints
{
    public static void MapReviewEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/events/{id:int}/reviews", (int id, ReviewService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.GetAsync(user.UserId(), user.ClubId(), id, ct));

        var mine = api.MapGroup("/events/{id:int}/reviews/mine").RequireAuthorization(Policies.Student);
        mine.MapPut("/", (int id, ReviewInput input, ReviewService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.SaveMineAsync(user.UserId(), id, input, ct).ThenNoContent());
        mine.MapDelete("/", (int id, ReviewService s, ClaimsPrincipal user, CancellationToken ct) =>
            s.DeleteMineAsync(user.UserId(), id, ct).ThenNoContent());

        var admin = api.MapGroup("/admin/reviews").RequireAuthorization(Policies.Administrator);
        admin.MapGet("/", (ReviewService s, CancellationToken ct) => s.RecentAsync(ct));
        admin.MapDelete("/{id:int}", (int id, ReviewService s, CancellationToken ct) => s.DeleteAsync(id, ct).ThenNoContent());
    }
}
