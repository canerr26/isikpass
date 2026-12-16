using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Tests.Data;

// Checks the rules that live in the database schema.
public sealed class AppDbTests : IDisposable
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly AppDb db;
    private readonly Event ev;
    private readonly User student;

    public AppDbTests()
    {
        connection.Open();
        db = NewContext();
        db.Database.EnsureCreated();

        var club = new Club { Name = "CS" };
        ev = new Event { Club = club, Title = "CTF", Location = "Lab", Price = 150.5m, Capacity = 10, StartsAt = DateTime.UtcNow.AddDays(3) };
        student = new User { FullName = "Ayşe", Email = "ayse@isik.edu.tr", StudentNumber = "1" };
        db.AddRange(ev, student);
        db.SaveChanges();
    }

    public void Dispose()
    {
        db.Dispose();
        connection.Dispose();
    }

    private AppDb NewContext() => new(new DbContextOptionsBuilder<AppDb>().UseSqlite(connection).Options);

    private Registration AddRegistration(RegistrationStatus status)
    {
        var reg = new Registration { EventId = ev.Id, UserId = student.Id, Status = status };
        db.Registrations.Add(reg);
        db.SaveChanges();
        return reg;
    }

    [Fact]
    public void Second_active_registration_for_same_event_is_rejected()
    {
        AddRegistration(RegistrationStatus.PendingPayment);
        Assert.Throws<DbUpdateException>(() => AddRegistration(RegistrationStatus.Confirmed));
    }

    [Fact]
    public void Inactive_registrations_do_not_block_a_new_one()
    {
        AddRegistration(RegistrationStatus.Cancelled);
        AddRegistration(RegistrationStatus.Expired);
        AddRegistration(RegistrationStatus.PendingPayment);
        Assert.Equal(3, db.Registrations.Count());
    }

    [Fact]
    public void Times_come_back_as_utc_and_values_round_trip()
    {
        using var fresh = NewContext();
        var loaded = fresh.Events.Single();
        Assert.Equal(DateTimeKind.Utc, loaded.StartsAt.Kind);
        Assert.Equal(150.5m, loaded.Price);
        Assert.Equal(EventStatus.Draft, loaded.Status);
    }

    [Fact]
    public void Enums_are_stored_as_text()
    {
        AddRegistration(RegistrationStatus.PaymentSubmitted);
        var stored = db.Database.SqlQueryRaw<string>("SELECT \"Status\" AS \"Value\" FROM \"Registrations\"").Single();
        Assert.Equal("PaymentSubmitted", stored);
    }

    [Fact]
    public void Concurrent_status_change_is_detected()
    {
        var reg = AddRegistration(RegistrationStatus.PendingPayment);
        using (var other = NewContext())
        {
            other.Registrations.Single().Status = RegistrationStatus.Cancelled;
            other.SaveChanges();
        }
        reg.Status = RegistrationStatus.PaymentSubmitted;
        Assert.Throws<DbUpdateConcurrencyException>(() => db.SaveChanges());
    }
}
