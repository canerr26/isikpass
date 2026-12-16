using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Auth;
using IsikPass.Api.Features.Clubs;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Features.Payments;
using IsikPass.Api.Features.Registrations;
using IsikPass.Api.Features.Tickets;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Hosting;

public static class Pipeline
{
    public static WebApplication UseIsikPass(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseDefaultFiles();
        app.UseStaticFiles();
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
        return app;
    }

    // Creates the schema on first run and adds demo data in Development. WAL lets readers work while one request writes.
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
