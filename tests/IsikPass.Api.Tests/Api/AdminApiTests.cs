using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class AdminApiTests : ApiTest
{
    [Fact]
    public async Task Only_administrators_reach_the_admin_api()
    {
        var student = await App.LoginAs(TestData.Student);
        var manager = await App.LoginAs(TestData.Manager);
        await (await student.GetAsync("/api/admin/stats")).Status(HttpStatusCode.Forbidden);
        await (await manager.GetAsync("/api/admin/users")).Status(HttpStatusCode.Forbidden);
        await (await App.Client().GetAsync("/api/admin/clubs")).Status(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Administrator_login_starts_on_the_admin_page()
    {
        var res = await App.Client().PostAsJsonAsync("/api/auth/login", new { email = TestData.Admin, password = TestData.Password });
        Assert.Equal("admin.html", (await res.Json()).Str("startPage"));
    }

    [Fact]
    public async Task Stats_count_the_whole_system()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync($"/api/events/{World.FreeEvent}/registrations", new { })).Status(HttpStatusCode.Created);

        var stats = await (await admin.GetAsync("/api/admin/stats")).Json();
        Assert.Equal(2, stats.Int("students"));
        Assert.Equal(2, stats.Int("managers"));
        Assert.Equal(2, stats.Int("clubs"));
        Assert.Equal(1, stats.Int("draftEvents"));
        Assert.Equal(1, stats.Int("activeRegistrations"));
    }

    [Fact]
    public async Task Users_can_be_searched_and_filtered_by_role()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var byName = await (await admin.GetAsync("/api/admin/users?q=ayşe")).Json();
        Assert.Equal(1, byName.Int("totalCount"));
        Assert.Equal(TestData.Student, byName.GetProperty("items")[0].Str("email"));

        var managers = await (await admin.GetAsync("/api/admin/users?role=EventManager")).Json();
        var clubs = managers.GetProperty("items").EnumerateArray().Select(u => u.Str("clubName")).Order();
        Assert.Equal(["Computer Science Club", "Robotics Club"], clubs);
    }

    [Fact]
    public async Task Staff_account_can_log_in_with_its_role_and_club()
    {
        var admin = await App.LoginAs(TestData.Admin);
        await (await admin.PostAsJsonAsync("/api/admin/users", new
        {
            fullName = "Mert Şahin", email = "Mert@isik.edu.tr", password = TestData.Password, role = "EventManager", clubId = World.RoboticsClub
        })).Status(HttpStatusCode.Created);

        var mert = await App.LoginAs("mert@isik.edu.tr");
        var me = await (await mert.GetAsync("/api/auth/me")).Json();
        Assert.Equal("EventManager", me.Str("role"));
        Assert.Equal(World.RoboticsClub, me.Int("clubId"));
    }

    [Fact]
    public async Task Invalid_staff_accounts_are_refused()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var problem = await (await admin.PostAsJsonAsync("/api/admin/users", new
        {
            fullName = "", email = "x@gmail.com", password = "short", role = "Student"
        })).Json(HttpStatusCode.BadRequest);
        Assert.Equal(["email", "fullName", "password", "role"], problem.FieldErrors());

        var noClub = await (await admin.PostAsJsonAsync("/api/admin/users", new
        {
            fullName = "No Club", email = "noclub@isik.edu.tr", password = "Club2026", role = "EventManager"
        })).Json(HttpStatusCode.BadRequest);
        Assert.Equal(["clubId"], noClub.FieldErrors());

        await (await admin.PostAsJsonAsync("/api/admin/users", new
        {
            fullName = "Copy", email = TestData.Manager, password = "Club2026", role = "Administrator"
        })).Status(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Changing_a_role_ends_the_old_session()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var student = await App.LoginAs(TestData.Student);

        await (await admin.PutAsJsonAsync($"/api/admin/users/{World.StudentId}/role", new { role = "EventManager" }))
            .Status(HttpStatusCode.BadRequest);
        await (await admin.PutAsJsonAsync($"/api/admin/users/{World.StudentId}/role", new { role = "EventManager", clubId = World.CsClub }))
            .Status(HttpStatusCode.NoContent);

        await (await student.GetAsync("/api/auth/me")).Status(HttpStatusCode.Unauthorized);
        var again = await App.LoginAs(TestData.Student);
        Assert.Equal("EventManager", (await (await again.GetAsync("/api/auth/me")).Json()).Str("role"));
    }

    [Fact]
    public async Task Administrator_cannot_change_their_own_role()
    {
        var admin = await App.LoginAs(TestData.Admin);
        await (await admin.PutAsJsonAsync($"/api/admin/users/{World.AdminId}/role", new { role = "Student" }))
            .Status(HttpStatusCode.Conflict);
        await (await admin.PutAsJsonAsync("/api/admin/users/9999/role", new { role = "Student" }))
            .Status(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Clubs_can_be_created_renamed_and_listed()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var created = await (await admin.PostAsJsonAsync("/api/admin/clubs", new { name = "Chess Club", description = "Weekly games." }))
            .Json(HttpStatusCode.Created);
        var id = created.Int("clubId");

        await (await admin.PostAsJsonAsync("/api/admin/clubs", new { name = "Chess Club" })).Status(HttpStatusCode.Conflict);
        await (await admin.PutAsJsonAsync($"/api/admin/clubs/{id}", new { name = "Chess & Go Club", description = "" }))
            .Status(HttpStatusCode.NoContent);
        await (await admin.PutAsJsonAsync($"/api/admin/clubs/{id}", new { name = " " })).Status(HttpStatusCode.BadRequest);

        var clubs = await (await admin.GetAsync("/api/admin/clubs")).Json();
        var cs = clubs.EnumerateArray().Single(c => c.Int("clubId") == World.CsClub);
        Assert.Equal(1, cs.Int("managers"));
        Assert.Equal(5, cs.Int("events"));
        Assert.Contains(clubs.EnumerateArray(), c => c.Str("name") == "Chess & Go Club");
    }

    [Fact]
    public async Task Administrator_sees_every_event_and_can_cancel_any()
    {
        var admin = await App.LoginAs(TestData.Admin);
        var drafts = await (await admin.GetAsync("/api/admin/events?status=Draft")).Json();
        Assert.Equal("Secret Draft", drafts[0].Str("title"));

        var student = await App.LoginAs(TestData.Student);
        await (await student.PostAsJsonAsync($"/api/events/{World.RoboticsEvent}/registrations", new { })).Status(HttpStatusCode.Created);
        await (await admin.PostAsync($"/api/admin/events/{World.RoboticsEvent}/cancel", null)).Status(HttpStatusCode.NoContent);

        var status = await App.Db(db => db.Registrations.Where(r => r.EventId == World.RoboticsEvent).Select(r => r.Status).SingleAsync());
        Assert.Equal(RegistrationStatus.Cancelled, status);
        await (await admin.PostAsync("/api/admin/events/9999/cancel", null)).Status(HttpStatusCode.NotFound);
    }
}
