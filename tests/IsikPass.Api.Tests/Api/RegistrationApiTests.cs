using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class RegistrationApiTests : ApiTest
{
    private static Task<HttpResponseMessage> Register(HttpClient client, int eventId) =>
        client.PostAsJsonAsync($"/api/events/{eventId}/registrations", new { });

    private Task<int> ReservedSeats(int eventId) =>
        App.Db(db => db.Events.Where(e => e.Id == eventId).Select(e => e.ReservedSeats).SingleAsync());

    [Fact]
    public async Task Paid_event_registration_waits_for_payment()
    {
        var client = await App.LoginAs(TestData.Student);
        var created = await (await Register(client, World.PaidEvent)).Json(HttpStatusCode.Created);

        Assert.Equal("PendingPayment", created.Str("status"));
        Assert.Matches(@"^IP-2026-\d{5}$", created.Str("paymentCode"));
        Assert.Equal(App.Now.AddHours(24), created.GetProperty("paymentDeadline").GetDateTime());
        Assert.Equal(1, await ReservedSeats(World.PaidEvent));

        var detail = await (await client.GetAsync($"/api/events/{World.PaidEvent}")).Json();
        Assert.Equal(created.Int("registrationId"), detail.GetProperty("myRegistration").Int("registrationId"));
        Assert.Equal(39, detail.Int("remainingSeats"));
    }

    [Fact]
    public async Task Free_event_registration_comes_with_a_ticket()
    {
        var client = await App.LoginAs(TestData.Student);
        Assert.Equal("Confirmed", (await (await Register(client, World.FreeEvent)).Json(HttpStatusCode.Created)).Str("status"));

        var mine = (await (await client.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal("Active", mine.Str("ticketStatus"));
        Assert.True(mine.Int("ticketId") > 0);
        Assert.True(mine.IsNull("paymentMethod"));
    }

    [Fact]
    public async Task Payment_method_can_be_chosen_when_registering()
    {
        var client = await App.LoginAs(TestData.Student);
        await client.PostAsJsonAsync($"/api/events/{World.PaidEvent}/registrations", new { paymentMethod = "Cash" });
        Assert.Equal("Cash", (await (await client.GetAsync("/api/registrations/mine")).Json())[0].Str("paymentMethod"));
    }

    [Fact]
    public async Task Registering_twice_is_a_conflict()
    {
        var client = await App.LoginAs(TestData.Student);
        await Register(client, World.PaidEvent);
        var problem = await (await Register(client, World.PaidEvent)).Json(HttpStatusCode.Conflict);
        Assert.Equal("You already have a registration for this event.", problem.Str("detail"));
    }

    [Theory]
    [InlineData(nameof(TestData.World.FullEvent), "Event full")]
    [InlineData(nameof(TestData.World.ClosedEvent), "Registration closed")]
    public async Task Full_or_closed_event_is_a_conflict(string which, string title)
    {
        var eventId = which == nameof(TestData.World.FullEvent) ? World.FullEvent : World.ClosedEvent;
        var client = await App.LoginAs(TestData.Student);
        Assert.Equal(title, (await (await Register(client, eventId)).Json(HttpStatusCode.Conflict)).Str("title"));
    }

    [Fact]
    public async Task Draft_event_cannot_be_registered_for()
    {
        var client = await App.LoginAs(TestData.Student);
        await (await Register(client, World.DraftEvent)).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Managers_cannot_register()
    {
        var client = await App.LoginAs(TestData.Manager);
        await (await Register(client, World.PaidEvent)).Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task My_registrations_are_newest_first_with_contract_fields()
    {
        var client = await App.LoginAs(TestData.Student);
        await Register(client, World.FreeEvent);
        App.Time.Advance(TimeSpan.FromMinutes(5));
        await Register(client, World.PaidEvent);

        var list = (await (await client.GetAsync("/api/registrations/mine")).Json()).EnumerateArray().ToArray();
        Assert.Equal(["Cyber Security CTF", "Game Jam"], list.Select(r => r.Str("eventTitle")));
        var paid = list[0];
        Assert.Equal("Computer Science Club", paid.Str("clubName"));
        Assert.Equal("Block A", paid.Str("location"));
        Assert.Equal(150, paid.GetProperty("price").GetDecimal());
        Assert.True(paid.IsNull("ticketId"));
        Assert.True(paid.IsNull("rejectionNote"));
        Assert.False(paid.GetProperty("cancelledWithPayment").GetBoolean());
    }

    [Fact]
    public async Task Others_do_not_see_my_registrations()
    {
        var client = await App.LoginAs(TestData.Student);
        await Register(client, World.FreeEvent);
        var other = await App.LoginAs(TestData.OtherStudent);
        Assert.Equal(0, (await (await other.GetAsync("/api/registrations/mine")).Json()).GetArrayLength());
    }

    [Fact]
    public async Task Cancelling_frees_the_seat_and_voids_the_ticket()
    {
        var client = await App.LoginAs(TestData.Student);
        var id = (await (await Register(client, World.FreeEvent)).Json(HttpStatusCode.Created)).Int("registrationId");

        await (await client.DeleteAsync($"/api/registrations/{id}")).Status(HttpStatusCode.NoContent);
        Assert.Equal(0, await ReservedSeats(World.FreeEvent));
        var mine = (await (await client.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal("Cancelled", mine.Str("status"));
        Assert.Equal("Void", mine.Str("ticketStatus"));

        await (await client.DeleteAsync($"/api/registrations/{id}")).Status(HttpStatusCode.Conflict);
        await (await Register(client, World.FreeEvent)).Status(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Cannot_cancel_someone_elses_registration()
    {
        var client = await App.LoginAs(TestData.Student);
        var id = (await (await Register(client, World.FreeEvent)).Json(HttpStatusCode.Created)).Int("registrationId");
        var other = await App.LoginAs(TestData.OtherStudent);
        await (await other.DeleteAsync($"/api/registrations/{id}")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cannot_cancel_after_the_event_started()
    {
        var client = await App.LoginAs(TestData.Student);
        var id = (await (await Register(client, World.FreeEvent)).Json(HttpStatusCode.Created)).Int("registrationId");
        App.Time.Advance(TimeSpan.FromDays(7));
        client = await App.LoginAs(TestData.Student); // the old session has expired by now
        await (await client.DeleteAsync($"/api/registrations/{id}")).Status(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Parallel_requests_never_oversell_the_last_seats()
    {
        const int capacity = 3, students = 12;
        var emails = await App.Db(async db =>
        {
            (await db.Events.FindAsync(World.PaidEvent))!.Capacity = capacity;
            var users = Enumerable.Range(0, students).Select(i => new User
            {
                FullName = $"Student {i}", Email = $"s{i}@isik.edu.tr", StudentNumber = $"N{i}", Role = Role.Student,
                PasswordHash = new PasswordHasher<User>().HashPassword(null!, TestData.Password)
            }).ToList();
            db.Users.AddRange(users);
            await db.SaveChangesAsync();
            return users.Select(u => u.Email).ToList();
        });
        var clients = await Task.WhenAll(emails.Select(App.LoginAs));

        var responses = await Task.WhenAll(clients.Select(c => Register(c, World.PaidEvent)));

        Assert.Equal(capacity, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(students - capacity, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(capacity, await ReservedSeats(World.PaidEvent));
    }

    [Fact]
    public async Task Double_click_creates_one_registration()
    {
        var client = await App.LoginAs(TestData.Student);
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Register(client, World.PaidEvent)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(1, await ReservedSeats(World.PaidEvent));
    }
}
