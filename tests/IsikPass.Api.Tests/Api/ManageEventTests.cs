using System.Net;
using System.Net.Http.Json;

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
}
