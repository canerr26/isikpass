using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Admin;
using IsikPass.Api.Features.Auth;
using IsikPass.Api.Features.Clubs;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Features.Payments;
using IsikPass.Api.Features.Registrations;
using IsikPass.Api.Features.Reviews;
using IsikPass.Api.Features.Tickets;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Hosting;

public static class Pipeline
{
    public static WebApplication UseIsikPass(this WebApplication app)
    {
        // Behind a reverse proxy, take the client address and scheme from it (loopback proxies only by default).
        app.UseForwardedHeaders(new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        });
        if (app.Environment.IsProduction())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }
        app.UseSecurityHeaders();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseDefaultFiles();
        // Browsers revalidate pages and scripts, so a new release shows at once.
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache"
        });
        app.UseCsrfGuard();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        var api = app.MapGroup("/api").RequireAuthorization();
        api.MapAuthEndpoints();
        api.MapClubEndpoints();
        api.MapEventEndpoints();
        api.MapRegistrationEndpoints();
        api.MapPaymentEndpoints();
        api.MapTicketEndpoints();
        api.MapReviewEndpoints();
        api.MapAdminEndpoints();
        return app;
    }

    // Creates the schema, adds demo data in Development. WAL lets reads run during a write.
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        if (app.Environment.IsDevelopment())
            await DemoData.SeedAsync(db, app.Services.GetRequiredService<Clock>(), app.Services.GetRequiredService<IPasswordHasher<User>>());
    }
}
