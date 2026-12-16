using System.Net;
using System.Text.Json;

namespace IsikPass.Api.Tests.Api;

public class EventApiTests : ApiTest
{
    private async Task<JsonElement> List(string query = "")
    {
        var client = await App.LoginAs(TestData.Student);
        return await (await client.GetAsync("/api/events" + query)).Json();
    }

    private static string[] Titles(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(e => e.Str("title")).ToArray();

    [Fact]
    public async Task List_shows_upcoming_published_events_by_start_time()
    {
        var page = await List();
        Assert.Equal(["Closed Talk", "Cyber Security CTF", "Sold Out Concert", "Arduino Workshop", "Game Jam"], Titles(page));
        Assert.Equal(5, page.Int("totalCount"));
        Assert.Equal(20, page.Int("pageSize"));
    }

    [Fact]
    public async Task List_item_has_contract_fields()
    {
        var items = (await List("?q=sold")).GetProperty("items");
        var full = items[0];
        Assert.Equal("Computer Science Club", full.Str("clubName"));
        Assert.Equal(0, full.Int("remainingSeats"));
        Assert.True(full.GetProperty("registrationOpen").GetBoolean());
        Assert.Equal("Published", full.Str("status"));
        Assert.EndsWith("Z", full.Str("startDateTime"));
    }

    [Theory]
    [InlineData("?q=CTF", 1)]
    [InlineData("?q=workshop%20description", 1)]
    [InlineData("?q=%25", 0)]
    [InlineData("?maxPrice=0", 2)]
    [InlineData("?minPrice=1", 3)]
    [InlineData("?minPrice=1&maxPrice=150", 2)]
    [InlineData("?to=2026-05-05", 3)]
    [InlineData("?from=2026-05-06&to=2026-05-07", 2)]
    public async Task List_filters_combine(string query, int expected) =>
        Assert.Equal(expected, (await List(query)).Int("totalCount"));

    [Fact]
    public async Task List_filters_by_club() =>
        Assert.Equal(["Arduino Workshop"], Titles(await List($"?clubId={World.RoboticsClub}")));

    [Fact]
    public async Task List_pages_beyond_the_end_are_empty()
    {
        var page = await List("?page=2");
        Assert.Empty(Titles(page));
        Assert.Equal(5, page.Int("totalCount"));
    }

    [Fact]
    public async Task Bad_query_value_is_a_bad_request()
    {
        var client = await App.LoginAs(TestData.Student);
        await (await client.GetAsync("/api/events?from=yesterday")).Status(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Anonymous_cannot_browse() =>
        await (await App.Client().GetAsync("/api/events")).Status(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Closed_event_is_listed_but_not_open()
    {
        var closed = (await List("?q=closed")).GetProperty("items")[0];
        Assert.False(closed.GetProperty("registrationOpen").GetBoolean());
    }

    [Fact]
    public async Task Detail_adds_description_capacity_and_my_registration()
    {
        var client = await App.LoginAs(TestData.Student);
        var detail = await (await client.GetAsync($"/api/events/{World.PaidEvent}")).Json();
        Assert.Equal("Cyber Security CTF description", detail.Str("description"));
        Assert.Equal(40, detail.Int("capacity"));
        Assert.Equal(24, detail.Int("paymentWindowHours"));
        Assert.Equal(150, detail.GetProperty("price").GetDecimal());
        Assert.True(detail.IsNull("myRegistration"));
    }

    [Fact]
    public async Task Draft_is_hidden_from_students_but_not_from_its_club()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.GetAsync($"/api/events/{World.DraftEvent}")).Status(HttpStatusCode.NotFound);

        var otherClub = await App.LoginAs(TestData.RoboticsManager);
        await (await otherClub.GetAsync($"/api/events/{World.DraftEvent}")).Status(HttpStatusCode.NotFound);

        var manager = await App.LoginAs(TestData.Manager);
        Assert.Equal("Draft", (await (await manager.GetAsync($"/api/events/{World.DraftEvent}")).Json()).Str("status"));
    }

    [Fact]
    public async Task Unknown_event_is_404_problem()
    {
        var client = await App.LoginAs(TestData.Student);
        var problem = await (await client.GetAsync("/api/events/999")).Json(HttpStatusCode.NotFound);
        Assert.Equal("This event does not exist.", problem.Str("detail"));
    }

    [Fact]
    public async Task Manager_sees_published_events_of_own_club()
    {
        var manager = await App.LoginAs(TestData.Manager);
        var titles = (await (await manager.GetAsync("/api/events/mine")).Json()).EnumerateArray().Select(e => e.Str("title"));
        Assert.Equal(["Closed Talk", "Cyber Security CTF", "Sold Out Concert", "Game Jam"], titles);
    }

    [Fact]
    public async Task Student_cannot_use_manager_list()
    {
        var student = await App.LoginAs(TestData.Student);
        await (await student.GetAsync("/api/events/mine")).Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Clubs_are_listed_by_name()
    {
        var client = await App.LoginAs(TestData.Student);
        var clubs = (await (await client.GetAsync("/api/clubs")).Json()).EnumerateArray().ToArray();
        Assert.Equal(["Computer Science Club", "Robotics Club"], clubs.Select(c => c.Str("name")));
        Assert.Equal(World.CsClub, clubs[0].Int("clubId"));
    }
}
