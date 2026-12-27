using System.Net;
using System.Net.Http.Json;

namespace IsikPass.Api.Tests.Api;

public class ReviewApiTests : ApiTest
{
    // The student takes a (confirmed) seat at the free event.
    private async Task<HttpClient> AttendFreeEvent(string email = TestData.Student)
    {
        var client = await App.LoginAs(email);
        await (await client.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { })).Status(HttpStatusCode.Created);
        return client;
    }

    // A week later the event is over; sessions from before have expired, so everyone logs in again.
    private void EventTakesPlace() => App.Time.Advance(TimeSpan.FromDays(7));

    private string Reviews => $"/api/events/{World.FreeEvent}/reviews";

    [Fact]
    public async Task Participant_reviews_after_the_event_and_sees_the_average()
    {
        await AttendFreeEvent();
        await AttendFreeEvent(TestData.OtherStudent);
        EventTakesPlace();
        var ayse = await App.LoginAs(TestData.Student);
        var burak = await App.LoginAs(TestData.OtherStudent);

        await (await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 4, comment = "  Fun night  " })).Status(HttpStatusCode.NoContent);
        await (await burak.PutAsJsonAsync(Reviews + "/mine", new { rating = 5 })).Status(HttpStatusCode.NoContent);

        var page = await (await ayse.GetAsync(Reviews)).Json();
        Assert.Equal(4.5, page.GetProperty("averageRating").GetDouble());
        Assert.Equal(2, page.Int("count"));
        Assert.True(page.GetProperty("canReview").GetBoolean());
        var mine = page.GetProperty("mine");
        Assert.Equal("Fun night", mine.Str("comment"));
        Assert.Equal("Ayşe D.", mine.Str("author"));
        Assert.True(page.GetProperty("items")[0].GetProperty("isMine").GetBoolean()); // own review comes first
    }

    [Fact]
    public async Task Saving_again_replaces_the_review()
    {
        await AttendFreeEvent();
        EventTakesPlace();
        var ayse = await App.LoginAs(TestData.Student);
        await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 2, comment = "Meh" });
        await (await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 5, comment = "Changed my mind" })).Status(HttpStatusCode.NoContent);

        var page = await (await ayse.GetAsync(Reviews)).Json();
        Assert.Equal(1, page.Int("count"));
        Assert.Equal(5, page.GetProperty("mine").Int("rating"));
        Assert.False(page.GetProperty("mine").IsNull("updatedAt"));
    }

    [Fact]
    public async Task Reviews_wait_until_the_event_has_started()
    {
        var ayse = await AttendFreeEvent();
        Assert.False((await (await ayse.GetAsync(Reviews)).Json()).GetProperty("canReview").GetBoolean());
        var problem = await (await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 5 })).Json(HttpStatusCode.Conflict);
        Assert.Equal("Not possible", problem.Str("title"));
    }

    [Fact]
    public async Task Students_without_a_confirmed_seat_cannot_review()
    {
        var pending = await App.LoginAs(TestData.Student);
        await (await pending.PostAsJsonAsync($"/api/events/{World.PaidEvent}/registrations", new { })).Status(HttpStatusCode.Created);
        EventTakesPlace();
        var student = await App.LoginAs(TestData.Student);

        await (await student.PutAsJsonAsync($"/api/events/{World.PaidEvent}/reviews/mine", new { rating = 3 })).Status(HttpStatusCode.Conflict);
        var other = await App.LoginAs(TestData.OtherStudent);
        await (await other.PutAsJsonAsync(Reviews + "/mine", new { rating = 3 })).Status(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Bad_input_and_hidden_events_are_refused()
    {
        await AttendFreeEvent();
        EventTakesPlace();
        var ayse = await App.LoginAs(TestData.Student);
        var problem = await (await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 6, comment = new string('x', 1001) }))
            .Json(HttpStatusCode.BadRequest);
        Assert.Equal(["comment", "rating"], problem.FieldErrors());

        await (await ayse.GetAsync($"/api/events/{World.DraftEvent}/reviews")).Status(HttpStatusCode.NotFound);
        await (await ayse.GetAsync("/api/events/9999/reviews")).Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Student_can_delete_their_review()
    {
        await AttendFreeEvent();
        EventTakesPlace();
        var ayse = await App.LoginAs(TestData.Student);
        await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 1 });

        await (await ayse.DeleteAsync(Reviews + "/mine")).Status(HttpStatusCode.NoContent);
        await (await ayse.DeleteAsync(Reviews + "/mine")).Status(HttpStatusCode.NotFound);
        Assert.Equal(0, (await (await ayse.GetAsync(Reviews)).Json()).Int("count"));
    }

    [Fact]
    public async Task Managers_read_reviews_but_cannot_write_them()
    {
        var manager = await App.LoginAs(TestData.Manager);
        Assert.Equal(0, (await (await manager.GetAsync(Reviews)).Json()).Int("count"));
        await (await manager.PutAsJsonAsync(Reviews + "/mine", new { rating = 5 })).Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Administrator_moderates_reviews()
    {
        await AttendFreeEvent();
        EventTakesPlace();
        var ayse = await App.LoginAs(TestData.Student);
        await ayse.PutAsJsonAsync(Reviews + "/mine", new { rating = 1, comment = "Spam spam" });

        var admin = await App.LoginAs(TestData.Admin);
        var list = await (await admin.GetAsync("/api/admin/reviews")).Json();
        var row = list[0];
        Assert.Equal("Ayşe Demir", row.Str("author"));
        Assert.Equal("Game Jam", row.Str("eventTitle"));
        Assert.Equal(1, (await (await admin.GetAsync("/api/admin/stats")).Json()).Int("reviews"));

        await (await admin.DeleteAsync($"/api/admin/reviews/{row.Int("reviewId")}")).Status(HttpStatusCode.NoContent);
        await (await ayse.GetAsync("/api/admin/reviews")).Status(HttpStatusCode.Forbidden);
        Assert.Equal(0, (await (await ayse.GetAsync(Reviews)).Json()).Int("count"));
    }
}
