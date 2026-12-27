using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Hosting;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IsikPass.Api.Tests.Api;

public class DemoDataTests : IAsyncLifetime
{
    private readonly TestApp app = new();

    public async Task InitializeAsync() => await app.Db(Seed);

    public async Task DisposeAsync() => await app.DisposeAsync();

    private Task Seed(AppDb db) => DemoData.SeedAsync(db, app.Services);

    [Fact]
    public async Task Demo_world_is_consistent_and_seeded_once()
    {
        await app.Db(Seed);

        Assert.Equal(4, await app.Db(db => db.Users.CountAsync()));
        Assert.Equal(6, await app.Db(db => db.Events.CountAsync()));
        Assert.Equal(6, Directory.GetFiles(app.ImageFolder, "*.jpg").Length); // every demo event has a photo, seeded once
        Assert.False(await app.Db(db => db.Events.AnyAsync(e => e.ImageFile == null)));
        Assert.Equal(1, await app.Db(db => db.Reviews.CountAsync()));
        var seats = await app.Db(db => db.Events.SumAsync(e => e.ReservedSeats));
        Assert.Equal(await app.Db(db => db.Registrations.CountAsync()), seats);
    }

    [Fact]
    public async Task Demo_tickets_work_at_the_cs_club_gate()
    {
        var manager = app.Client();
        await (await manager.PostAsJsonAsync("/api/auth/login", new { email = "can.yildiz@isik.edu.tr", password = DemoData.Password }))
            .Status(HttpStatusCode.OK);
        var gameJam = await app.Db(db => db.Events.Where(e => e.Title == "Game Jam Weekend").Select(e => e.Id).SingleAsync());

        async Task<string> Scan(string code) => (await (await manager.PostAsJsonAsync($"/api/events/{gameJam}/validate",
            new { tokenOrCode = code })).Json()).Str("result");

        Assert.Equal("VALID", await Scan("ip-game-0001"));
        Assert.Equal("INVALID", await Scan("IP-ROBO-0002"));
    }
}
