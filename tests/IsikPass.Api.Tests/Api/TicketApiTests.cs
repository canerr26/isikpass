using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class TicketApiTests : ApiTest
{
    // Registers the student for the free event and returns the ticket id.
    private async Task<int> FreeTicket()
    {
        var client = await App.LoginAs(TestData.Student);
        await (await client.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { })).Status(HttpStatusCode.Created);
        return (await (await client.GetAsync("/api/registrations/mine")).Json())[0].Int("ticketId");
    }

    private Task<Ticket> TicketRow(int id) => App.Db(db => db.Tickets.AsNoTracking().SingleAsync(t => t.Id == id));

    private async Task<System.Text.Json.JsonElement> Scan(HttpClient manager, int eventId, string input) =>
        await (await manager.PostAsJsonAsync($"/api/events/{eventId}/validate", new { tokenOrCode = input })).Json();

    [Fact]
    public async Task Ticket_shows_holder_and_event_but_not_the_token()
    {
        var id = await FreeTicket();
        var client = await App.LoginAs(TestData.Student);
        var res = await client.GetAsync($"/api/tickets/{id}");
        var ticket = await res.Json();

        Assert.Equal("Ayşe Demir", ticket.GetProperty("holder").Str("fullName"));
        Assert.Equal("Game Jam", ticket.GetProperty("event").Str("title"));
        Assert.Matches("^IP-[0-9A-F]{4}-[0-9A-F]{4}$", ticket.Str("ticketCode"));
        Assert.Equal("Active", ticket.Str("status"));
        Assert.DoesNotContain((await TicketRow(id)).Token, await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Qr_is_a_png_for_the_owner_only()
    {
        var id = await FreeTicket();
        var owner = await App.LoginAs(TestData.Student);
        var res = await owner.GetAsync($"/api/tickets/{id}/qr.png");
        await res.Status(HttpStatusCode.OK);
        Assert.Equal("image/png", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], (await res.Content.ReadAsByteArrayAsync())[..4]);

        var other = await App.LoginAs(TestData.OtherStudent);
        await (await other.GetAsync($"/api/tickets/{id}/qr.png")).Status(HttpStatusCode.NotFound);
        await (await other.GetAsync($"/api/tickets/{id}")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task First_scan_admits_and_second_reports_already_used()
    {
        var ticket = await TicketRow(await FreeTicket());
        var manager = await App.LoginAs(TestData.Manager);

        var first = await Scan(manager, World.FreeEvent, ticket.Token);
        Assert.Equal("VALID", first.Str("result"));
        Assert.Equal("22SOFT1001", first.Str("studentNumber"));
        Assert.False(first.TryGetProperty("firstUsedAt", out _));

        App.Time.Advance(TimeSpan.FromMinutes(5));
        var second = await Scan(manager, World.FreeEvent, ticket.Code.ToLowerInvariant());
        Assert.Equal("ALREADY_USED", second.Str("result"));
        Assert.Equal(App.Now.AddMinutes(-5), second.GetProperty("firstUsedAt").GetDateTime());

        Assert.Equal(2, await App.Db(db => db.ScanLogs.CountAsync()));
    }

    [Fact]
    public async Task Parallel_scans_admit_the_ticket_once()
    {
        var ticket = await TicketRow(await FreeTicket());
        var manager = await App.LoginAs(TestData.Manager);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Scan(manager, World.FreeEvent, ticket.Token)));
        Assert.Single(results, r => r.Str("result") == "VALID");
        Assert.All(results.Where(r => r.Str("result") != "VALID"), r => Assert.Equal("ALREADY_USED", r.Str("result")));
    }

    [Fact]
    public async Task Unknown_void_or_other_event_tickets_are_invalid()
    {
        var ticket = await TicketRow(await FreeTicket());
        var manager = await App.LoginAs(TestData.Manager);

        Assert.Equal("INVALID", (await Scan(manager, World.FreeEvent, "IP-0000-0000")).Str("result"));
        Assert.Equal("INVALID", (await Scan(manager, World.FreeEvent, "")).Str("result"));
        Assert.Equal("INVALID", (await Scan(manager, World.PaidEvent, ticket.Token)).Str("result"));

        var student = await App.LoginAs(TestData.Student);
        await (await student.DeleteAsync($"/api/registrations/{ticket.RegistrationId}")).Status(HttpStatusCode.NoContent);
        var voided = await Scan(manager, World.FreeEvent, ticket.Code);
        Assert.Equal("INVALID", voided.Str("result"));
        Assert.False(voided.TryGetProperty("name", out _));
    }

    [Fact]
    public async Task Gate_is_limited_to_the_managers_club()
    {
        var manager = await App.LoginAs(TestData.RoboticsManager);
        await (await manager.PostAsJsonAsync($"/api/events/{World.FreeEvent}/validate", new { tokenOrCode = "x" }))
            .Status(HttpStatusCode.NotFound);

        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync($"/api/events/{World.FreeEvent}/validate", new { tokenOrCode = "x" }))
            .Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Long_input_is_cut_in_the_scan_log()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await Scan(manager, World.FreeEvent, new string('x', 500));
        var log = await App.Db(db => db.ScanLogs.SingleAsync());
        Assert.Equal(100, log.RawInput.Length);
        Assert.Equal(ScanResult.Invalid, log.Result);
    }

    [Fact]
    public async Task Qr_token_is_logged_as_the_ticket_code()
    {
        var ticket = await TicketRow(await FreeTicket());
        var manager = await App.LoginAs(TestData.Manager);
        Assert.Equal("VALID", (await Scan(manager, World.FreeEvent, ticket.Token)).Str("result"));

        var log = await App.Db(db => db.ScanLogs.SingleAsync());
        Assert.Equal("QR " + ticket.Code, log.RawInput);
        Assert.DoesNotContain(ticket.Token, log.RawInput);
    }
}
