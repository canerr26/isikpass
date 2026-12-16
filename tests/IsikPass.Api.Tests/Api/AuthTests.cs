using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Api;

public class AuthTests : ApiTest
{
    private static object NewStudent(string email = "elif@isik.edu.tr", string number = "23COMP2001") => new
    {
        fullName = "Elif Şahin",
        studentNumber = number,
        email,
        department = "Computer Engineering",
        password = "Secret123",
        privacyAccepted = true
    };

    [Fact]
    public async Task Student_can_register_log_in_and_read_profile()
    {
        var client = App.Client();
        var created = await (await client.PostAsJsonAsync("/api/auth/register", NewStudent("Elif@ISIK.edu.tr"))).Json(HttpStatusCode.Created);
        Assert.True(created.Int("userId") > 0);

        var login = await (await client.PostAsJsonAsync("/api/auth/login", new { email = "elif@isik.edu.tr", password = "Secret123" })).Json();
        Assert.Equal("Student", login.Str("role"));
        Assert.Equal("events.html", login.Str("startPage"));

        var me = await (await client.GetAsync("/api/auth/me")).Json();
        Assert.Equal("elif@isik.edu.tr", me.Str("email"));
        Assert.Equal("Elif Şahin", me.Str("fullName"));
        Assert.True(me.IsNull("clubId"));
    }

    [Fact]
    public async Task Password_is_stored_as_a_hash()
    {
        await App.Client().PostAsJsonAsync("/api/auth/register", NewStudent());
        var hash = await App.Db(db => db.Users.Where(u => u.Email == "elif@isik.edu.tr").Select(u => u.PasswordHash).SingleAsync());
        Assert.DoesNotContain("Secret123", hash);
    }

    [Fact]
    public async Task Invalid_registration_lists_every_bad_field()
    {
        var res = await App.Client().PostAsJsonAsync("/api/auth/register", new { email = "x@gmail.com", password = "short" });
        var problem = await res.Json(HttpStatusCode.BadRequest);
        Assert.Equal(["department", "email", "fullName", "password", "privacyAccepted", "studentNumber"], problem.FieldErrors());
        Assert.Equal("Please correct the marked fields.", problem.Str("detail"));
    }

    [Theory]
    [InlineData(TestData.Student, "99NEW0001")]
    [InlineData("new@isik.edu.tr", "22SOFT1001")]
    public async Task Existing_email_or_student_number_is_a_conflict(string email, string number)
    {
        var res = await App.Client().PostAsJsonAsync("/api/auth/register", NewStudent(email, number));
        Assert.Equal("Account exists", (await res.Json(HttpStatusCode.Conflict)).Str("title"));
    }

    [Fact]
    public async Task Parallel_sign_ups_create_one_account()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 6)
            .Select(_ => App.Client().PostAsJsonAsync("/api/auth/register", NewStudent())));

        Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(results.Where(r => r.StatusCode != HttpStatusCode.Created),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }

    [Theory]
    [InlineData(TestData.Student, "Wrong1234")]
    [InlineData("nobody@isik.edu.tr", TestData.Password)]
    public async Task Wrong_credentials_are_refused(string email, string password)
    {
        var res = await App.Client().PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal("E-mail address or password is wrong.", (await res.Json(HttpStatusCode.Unauthorized)).Str("detail"));
    }

    [Fact]
    public async Task Manager_starts_at_gate_page_and_sees_club()
    {
        var client = App.Client();
        var login = await (await client.PostAsJsonAsync("/api/auth/login", new { email = TestData.Manager, password = TestData.Password })).Json();
        Assert.Equal("EventManager", login.Str("role"));
        Assert.Equal("gate.html", login.Str("startPage"));
        Assert.Equal(World.CsClub, (await (await client.GetAsync("/api/auth/me")).Json()).Int("clubId"));
    }

    [Fact]
    public async Task Anonymous_caller_gets_401_problem()
    {
        var problem = await (await App.Client().GetAsync("/api/auth/me")).Json(HttpStatusCode.Unauthorized);
        Assert.Equal(401, problem.Int("status"));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var client = await App.LoginAs(TestData.Student);
        await (await client.PostAsync("/api/auth/logout", null)).Status(HttpStatusCode.NoContent);
        await (await client.GetAsync("/api/auth/me")).Status(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Session_cookie_is_http_only_and_strict()
    {
        var res = await App.Client().PostAsJsonAsync("/api/auth/login", new { email = TestData.Student, password = TestData.Password });
        var cookie = Assert.Single(res.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task State_change_without_csrf_header_is_forbidden()
    {
        var res = await App.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = TestData.Student, password = TestData.Password });
        await res.Status(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Too_many_logins_are_throttled()
    {
        await using var app = new TestApp(new Dictionary<string, string> { ["IsikPass:LoginAttemptsPerMinute"] = "2" });
        var client = app.Client();
        var login = new { email = "x@isik.edu.tr", password = "nope" };
        await (await client.PostAsJsonAsync("/api/auth/login", login)).Status(HttpStatusCode.Unauthorized);
        await (await client.PostAsJsonAsync("/api/auth/login", login)).Status(HttpStatusCode.Unauthorized);
        await (await client.PostAsJsonAsync("/api/auth/login", login)).Status(HttpStatusCode.TooManyRequests);
    }
}
