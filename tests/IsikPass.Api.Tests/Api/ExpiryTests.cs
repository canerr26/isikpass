using System.Net;
using System.Net.Http.Json;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Registrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IsikPass.Api.Tests.Api;

public class ExpiryTests : ApiTest
{
    private async Task<int> Register(string email, int eventId)
    {
        var client = await App.LoginAs(email);
        return (await (await client.PostAsJsonAsync($"/api/events/{eventId}/registrations", new { }))
            .Json(HttpStatusCode.Created)).Int("registrationId");
    }

    private async Task<int> RunExpiry()
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ReservationExpiry>().RunAsync(CancellationToken.None);
    }

    private Task<RegistrationStatus> StatusOf(int id) =>
        App.Db(db => db.Registrations.Where(r => r.Id == id).Select(r => r.Status).SingleAsync());

    private Task<int> ReservedSeats(int eventId) =>
        App.Db(db => db.Events.Where(e => e.Id == eventId).Select(e => e.ReservedSeats).SingleAsync());

    [Fact]
    public async Task Unpaid_reservations_expire_after_the_deadline()
    {
        var unpaid = await Register(TestData.Student, World.PaidEvent);
        var free = await Register(TestData.OtherStudent, World.FreeEvent);

        Assert.Equal(0, await RunExpiry());
        App.Time.Advance(TimeSpan.FromHours(24));
        Assert.Equal(1, await RunExpiry());

        Assert.Equal(RegistrationStatus.Expired, await StatusOf(unpaid));
        Assert.Equal(RegistrationStatus.Confirmed, await StatusOf(free));
        Assert.Equal(0, await ReservedSeats(World.PaidEvent));
        Assert.Equal(0, await RunExpiry());
    }

    [Fact]
    public async Task Submitted_payments_are_left_for_review()
    {
        var id = await Register(TestData.Student, World.PaidEvent);
        var client = await App.LoginAs(TestData.Student);
        var form = new MultipartFormDataContent
        {
            { new StringContent("Ayşe"), "payerName" }, { new StringContent("R1"), "referenceNo" }, { new StringContent("2026-05-01"), "paymentDate" }
        };
        await (await client.PostAsync($"/api/registrations/{id}/payment", form)).Status(HttpStatusCode.Created);

        App.Time.Advance(TimeSpan.FromDays(2));
        Assert.Equal(0, await RunExpiry());
        Assert.Equal(RegistrationStatus.PaymentSubmitted, await StatusOf(id));
    }

    [Fact]
    public async Task Expired_student_can_register_again()
    {
        await Register(TestData.Student, World.PaidEvent);
        App.Time.Advance(TimeSpan.FromHours(25));
        await RunExpiry();

        await Register(TestData.Student, World.PaidEvent);
        Assert.Equal(1, await ReservedSeats(World.PaidEvent));
    }
}

// The background worker, with its timer switched on.
public class ExpiryWorkerTests : IAsyncLifetime
{
    private readonly TestApp app = new(new Dictionary<string, string> { ["IsikPass:ExpiryInterval"] = "00:01:00" });

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await app.DisposeAsync();

    [Fact]
    public async Task Worker_expires_reservations_on_its_own()
    {
        var world = await app.SeedAsync();
        var client = await app.LoginAs(TestData.Student);
        await (await client.PostAsJsonAsync($"/api/events/{world.PaidEvent}/registrations", new { })).Status(HttpStatusCode.Created);

        app.Time.Advance(TimeSpan.FromHours(25));

        var deadline = DateTime.UtcNow.AddSeconds(10);
        RegistrationStatus status;
        do
        {
            await Task.Delay(50);
            status = await app.Db(db => db.Registrations.Select(r => r.Status).SingleAsync());
        } while (status != RegistrationStatus.Expired && DateTime.UtcNow < deadline);
        Assert.Equal(RegistrationStatus.Expired, status);
    }
}
