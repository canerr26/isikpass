using IsikPass.Api.Domain;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using System.Security.Claims;

namespace IsikPass.Api.Features.Auth;

public static class AuthEndpoints
{
    public const string LoginRateLimit = "login";

    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        // Shares the login limit, so sign-ups cannot be used to probe which accounts exist at speed.
        auth.MapPost("/register", Register).AllowAnonymous().RequireRateLimiting(LoginRateLimit);
        auth.MapPost("/login", Login).AllowAnonymous().RequireRateLimiting(LoginRateLimit);
        auth.MapPost("/logout", (Delegate)Logout).AllowAnonymous();
        auth.MapGet("/me", Me);
    }

    private static async Task<Created<RegisterResponse>> Register(RegisterRequest request, AuthService auth, CancellationToken ct) =>
        TypedResults.Created((string?)null, new RegisterResponse(await auth.RegisterAsync(request, ct)));

    private static async Task<Results<Ok<LoginResponse>, ProblemHttpResult>> Login(
        LoginRequest request, AuthService auth, HttpContext http, CancellationToken ct)
    {
        var user = await auth.FindByCredentialsAsync(request.Email, request.Password, ct);
        if (user is null)
            return TypedResults.Problem(statusCode: 401, title: "Login failed", detail: "E-mail address or password is wrong.");

        await http.SignInAsync(Identity.ToPrincipal(user, CookieAuthenticationDefaults.AuthenticationScheme));
        return TypedResults.Ok(new LoginResponse(user.Role, StartPage(user.Role)));
    }

    private static async Task<NoContent> Logout(HttpContext http)
    {
        await http.SignOutAsync();
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> Me(
        ClaimsPrincipal principal, AuthService auth, CancellationToken ct)
    {
        var user = await auth.FindAsync(principal.UserId(), ct);
        if (user is null) return TypedResults.Unauthorized();
        return TypedResults.Ok(new MeResponse(user.Id, user.FullName, user.Email, user.Role, user.ClubId));
    }

    private static string StartPage(Role role) => role switch
    {
        Role.Administrator => "admin.html",
        Role.EventManager => "gate.html",
        _ => "events.html"
    };
}
