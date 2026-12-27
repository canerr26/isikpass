using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class ManageEventTests : ApiTest
{
    private object NewEvent(decimal price = 80, int capacity = 30) => new
    {
        title = "Robot Fight",
        description = "Bring a robot.",
        location = "Gym",
        startDateTime = App.Now.AddDays(10),
        registrationDeadline = App.Now.AddDays(9),
        price,
        capacity,
        paymentWindowHours = 48,
        paymentInstructions = "IBAN TR11"
    };

    [Fact]
    public async Task Created_event_stays_hidden_until_published()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var created = await (await manager.PostAsJsonAsync("/api/manage/events", NewEvent())).Json(HttpStatusCode.Created);
        var id = created.Int("eventId");

        var student = await App.LoginAs(TestData.Student);
        await (await student.GetAsync($"/api/events/{id}")).Status(HttpStatusCode.NotFound);

        await (await manager.PostAsync($"/api/manage/events/{id}/publish", null)).Status(HttpStatusCode.NoContent);
        var detail = await (await student.GetAsync($"/api/events/{id}")).Json();
        Assert.Equal("Robot Fight", detail.Str("title"));
        Assert.Equal(World.CsClub, detail.Int("clubId"));
        Assert.True(detail.GetProperty("registrationOpen").GetBoolean());
    }

    [Fact]
    public async Task Edit_form_gets_the_stored_values_of_own_events_only()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var form = await (await manager.GetAsync($"/api/manage/events/{World.PaidEvent}")).Json();
        Assert.Equal("Cyber Security CTF", form.Str("title"));
        Assert.Equal("IBAN TR00", form.Str("paymentInstructions"));
        Assert.Equal(40, form.Int("capacity"));

        await (await manager.GetAsync($"/api/manage/events/{World.RoboticsEvent}")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Publishing_twice_is_a_conflict()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await (await manager.PostAsync($"/api/manage/events/{World.PaidEvent}/publish", null)).Status(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_event_reports_fields()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var res = await manager.PostAsJsonAsync("/api/manage/events", new
        {
            title = "",
            location = "Gym",
            startDateTime = App.Now.AddDays(-1),
            registrationDeadline = App.Now.AddDays(1),
            price = 10,
            capacity = 0,
            paymentWindowHours = 0
        });
        var problem = await res.Json(HttpStatusCode.BadRequest);
        Assert.Equal(["capacity", "paymentInstructions", "paymentWindowHours", "registrationDeadline", "startDateTime", "title"],
            problem.FieldErrors());
    }

    [Fact]
    public async Task Manager_lists_all_own_events_including_drafts()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var statuses = (await (await manager.GetAsync("/api/manage/events")).Json()).EnumerateArray().Select(e => e.Str("status"));
        Assert.Contains("Draft", statuses);
        Assert.Equal(5, statuses.Count());
    }

    [Fact]
    public async Task Update_changes_the_event()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await (await manager.PutAsJsonAsync($"/api/manage/events/{World.PaidEvent}", NewEvent(price: 150))).Status(HttpStatusCode.NoContent);
        var detail = await (await manager.GetAsync($"/api/events/{World.PaidEvent}")).Json();
        Assert.Equal("Robot Fight", detail.Str("title"));
        Assert.Equal(48, detail.Int("paymentWindowHours"));
    }

    [Fact]
    public async Task Capacity_cannot_drop_below_taken_seats()
    {
        await App.Db(async db =>
        {
            (await db.Events.FindAsync(World.FullEvent))!.ReservedSeats = 5;
            await db.SaveChangesAsync();
        });
        var manager = await App.LoginAs(TestData.Manager);
        var url = $"/api/manage/events/{World.FullEvent}";
        await (await manager.PutAsJsonAsync(url, NewEvent(price: 100, capacity: 4))).Status(HttpStatusCode.Conflict);
        await (await manager.PutAsJsonAsync(url, NewEvent(price: 100, capacity: 5))).Status(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Price_is_fixed_once_students_registered()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var res = await manager.PutAsJsonAsync($"/api/manage/events/{World.FullEvent}", NewEvent(price: 99));
        Assert.Equal("The price cannot change after students have registered.", (await res.Json(HttpStatusCode.Conflict)).Str("detail"));
    }

    [Fact]
    public async Task Other_clubs_events_look_missing()
    {
        var manager = await App.LoginAs(TestData.RoboticsManager);
        await (await manager.PutAsJsonAsync($"/api/manage/events/{World.PaidEvent}", NewEvent())).Status(HttpStatusCode.NotFound);
        await (await manager.PostAsync($"/api/manage/events/{World.DraftEvent}/publish", null)).Status(HttpStatusCode.NotFound);
        await (await manager.PostAsync($"/api/manage/events/{World.PaidEvent}/cancel", null)).Status(HttpStatusCode.NotFound);
        await (await manager.GetAsync($"/api/manage/events/{World.PaidEvent}/participants")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Students_cannot_manage()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync("/api/manage/events", NewEvent())).Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Cancelling_event_cancels_registrations_and_voids_tickets()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { })).Status(HttpStatusCode.Created);

        var manager = await App.LoginAs(TestData.Manager);
        await (await manager.PostAsync($"/api/manage/events/{World.FreeEvent}/cancel", null)).Status(HttpStatusCode.NoContent);

        var mine = (await (await student.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal("Cancelled", mine.Str("status"));
        Assert.Equal("Void", mine.Str("ticketStatus"));
        await (await manager.PutAsJsonAsync($"/api/manage/events/{World.FreeEvent}", NewEvent(price: 0))).Status(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Participants_show_registered_students_and_check_ins()
    {
        var student = await App.LoginAs(TestData.Student);
        await student.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { });
        var other = await App.LoginAs(TestData.OtherStudent);
        await other.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { });

        var manager = await App.LoginAs(TestData.Manager);
        var list = await (await manager.GetAsync($"/api/manage/events/{World.FreeEvent}/participants")).Json();
        Assert.Equal(2, list.Int("registered"));
        Assert.Equal(0, list.Int("checkedIn"));
        var first = list.GetProperty("participants")[0];
        Assert.Equal("Ayşe Demir", first.Str("fullName"));
        Assert.Equal("Active", first.Str("ticketStatus"));
        Assert.Matches("^IP-", first.Str("ticketCode"));
    }

    private async Task<object> SameDates(int eventId, decimal price, string description)
    {
        var manager = await App.LoginAs(TestData.Manager);
        var e = await (await manager.GetAsync($"/api/events/{eventId}")).Json();
        return new
        {
            title = e.Str("title"),
            description,
            location = e.Str("location"),
            startDateTime = e.GetProperty("startDateTime").GetDateTime(),
            registrationDeadline = e.GetProperty("registrationDeadline").GetDateTime(),
            price,
            capacity = e.Int("capacity"),
            paymentWindowHours = e.Int("paymentWindowHours"),
            paymentInstructions = price > 0 ? "IBAN TR00" : ""
        };
    }

    [Fact]
    public async Task Event_can_be_edited_after_its_deadline_when_dates_stay()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var input = await SameDates(World.ClosedEvent, 0, "Fixed a typo");
        await (await manager.PutAsJsonAsync($"/api/manage/events/{World.ClosedEvent}", input)).Status(HttpStatusCode.NoContent);
        Assert.Equal("Fixed a typo", (await (await manager.GetAsync($"/api/events/{World.ClosedEvent}")).Json()).Str("description"));
    }

    [Fact]
    public async Task Earlier_start_pulls_in_open_payment_deadlines()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync($"/api/events/{World.PaidEvent}/registrations", new { })).Status(HttpStatusCode.Created);

        var newStart = App.Now.AddHours(12);
        var manager = await App.LoginAs(TestData.Manager);
        await (await manager.PutAsJsonAsync($"/api/manage/events/{World.PaidEvent}", new
        {
            title = "Cyber Security CTF",
            location = "Block A",
            startDateTime = newStart,
            registrationDeadline = App.Now.AddHours(6),
            price = 150,
            capacity = 40,
            paymentWindowHours = 24,
            paymentInstructions = "IBAN TR00"
        })).Status(HttpStatusCode.NoContent);

        var mine = (await (await student.GetAsync("/api/registrations/mine")).Json())[0];
        Assert.Equal(newStart, mine.GetProperty("paymentDeadline").GetDateTime().ToUniversalTime(), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Session_ends_when_the_managers_club_changes()
    {
        var manager = await App.LoginAs(TestData.Manager);
        await (await manager.GetAsync("/api/manage/events")).Status(HttpStatusCode.OK);

        await App.Db(db => db.Users.Where(u => u.Email == TestData.Manager)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.ClubId, World.RoboticsClub)));
        await (await manager.GetAsync("/api/manage/events")).Status(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        var res = await App.Client().GetAsync("/api/clubs");
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
    }
}
