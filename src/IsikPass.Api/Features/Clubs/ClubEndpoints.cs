using IsikPass.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Features.Clubs;

public sealed record ClubItem(int ClubId, string Name);

public static class ClubEndpoints
{
    public static void MapClubEndpoints(this RouteGroupBuilder api) =>
        api.MapGet("/clubs", (AppDb db, CancellationToken ct) => db.Clubs
            .OrderBy(c => c.Name)
            .Select(c => new ClubItem(c.Id, c.Name))
            .ToListAsync(ct));
}
