using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Admin;
using IsikPass.Api.Features.Auth;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Features.Payments;
using IsikPass.Api.Features.Registrations;
using IsikPass.Api.Features.Reviews;
using IsikPass.Api.Features.Tickets;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Hosting;

public static class ServiceSetup
{
    public static IServiceCollection AddIsikPass(this IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        services.Configure<AppOptions>(config.GetSection(AppOptions.Section));
        var options = config.GetSection(AppOptions.Section).Get<AppOptions>() ?? new AppOptions();

        services.AddDbContext<AppDb>(o => o.UseSqlite(ResolveDataSource(options.ConnectionString, env.ContentRootPath)));
        services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddProblemDetails();
        services.AddExceptionHandler<ProblemExceptionHandler>();
        AddSecurity(services, env);

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<Clock>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AuthService>();
        services.AddScoped<EventQueries>();
        services.AddScoped<EventCommands>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<ReservationExpiry>();
        services.AddHostedService<ExpiryWorker>();
        services.AddScoped<TicketIssuer>();
        services.AddScoped<PaymentService>();
        services.AddScoped<PaymentReview>();
        services.AddSingleton<ReceiptStore>();
        services.AddSingleton<EventImageStore>();
        services.AddScoped<EventImages>();
        services.AddSingleton<ReceiptReader>();
        services.AddScoped<TicketService>();
        services.AddScoped<GateService>();
        services.AddScoped<AdminOverview>();
        services.AddScoped<AdminUsers>();
        services.AddScoped<AdminClubs>();
        services.AddScoped<ReviewService>();
        return services;
    }

    private static void AddSecurity(IServiceCollection services, IWebHostEnvironment env)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
        {
            o.Cookie.Name = "IsikPass.Session";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            // Production runs on HTTPS only (see Pipeline), so the session cookie never travels in clear text there.
            o.Cookie.SecurePolicy = env.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.SlidingExpiration = true;
            // An API answers with status codes instead of redirects.
            o.Events.OnValidatePrincipal = Identity.ValidateAsync;
            o.Events.OnRedirectToLogin = ctx => SetStatus(ctx.Response, StatusCodes.Status401Unauthorized);
            o.Events.OnRedirectToAccessDenied = ctx => SetStatus(ctx.Response, StatusCodes.Status403Forbidden);
        });

        var authorization = services.AddAuthorizationBuilder();
        foreach (var role in Enum.GetNames<Role>()) authorization.AddPolicy(role, p => p.RequireRole(role));

        // Slows down password guessing and account probing: a few login or sign-up attempts per minute per client address.
        services.AddRateLimiter(o =>
        {
            o.AddPolicy(AuthEndpoints.LoginRateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = http.RequestServices.GetRequiredService<IOptions<AppOptions>>().Value.LoginAttemptsPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
            o.OnRejected = (ctx, _) => new ValueTask(Results.Problem(statusCode: StatusCodes.Status429TooManyRequests,
                title: "Too many attempts", detail: "Too many login attempts. Wait a minute and try again.")
                .ExecuteAsync(ctx.HttpContext));
        });
    }

    private static Task SetStatus(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    // Relative SQLite files live under the content root; the folder is created on demand.
    private static string ResolveDataSource(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (builder.DataSource is not (":memory:" or "") && builder.Mode != SqliteOpenMode.Memory)
        {
            builder.DataSource = Path.GetFullPath(builder.DataSource, contentRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        }
        return builder.ToString();
    }
}
