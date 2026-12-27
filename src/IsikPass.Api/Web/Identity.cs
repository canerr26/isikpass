using System.Security.Claims;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Web;

// One authorization policy per role, named after the role.
public static class Policies
{
    public const string Student = nameof(Role.Student);
    public const string EventManager = nameof(Role.EventManager);
    public const string Administrator = nameof(Role.Administrator);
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

    // Ends the session when the account is gone or its role or club changed, so old rights do not live on in the cookie.
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null || !int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            context.RejectPrincipal();
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<AppDb>();
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Role, u.ClubId })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (user is not null && principal.IsInRole(user.Role.ToString()) && principal.ClubId() == (user.ClubId ?? -1)) return;

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }

    // Managers without a club own no events, so -1 matches nothing.
    public static int ClubId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClubIdClaim), out var id) ? id : -1;
}
