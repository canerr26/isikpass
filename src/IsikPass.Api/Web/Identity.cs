using System.Security.Claims;
using IsikPass.Api.Domain;

namespace IsikPass.Api.Web;

public static class Policies
{
    public const string Student = nameof(Role.Student);
    public const string EventManager = nameof(Role.EventManager);
}

// Reads and writes the claims kept in the session cookie.
public static class Identity
{
    private const string ClubIdClaim = "club_id";

    public static ClaimsPrincipal ToPrincipal(User user, string scheme)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Role, user.Role.ToString())
        ];
        if (user.ClubId is int clubId) claims.Add(new(ClubIdClaim, clubId.ToString()));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, scheme));
    }

    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Managers without a club own no events, so -1 matches nothing.
    public static int ClubId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClubIdClaim), out var id) ? id : -1;
}
