using IsikPass.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace IsikPass.Api.Tests.Api;

// A small, fixed world that most API tests start from.
public static class TestData
{
    public const string Password = "Demo1234";
    public const string Student = "ayse@isik.edu.tr";
    public const string OtherStudent = "burak@isik.edu.tr";
    public const string Manager = "can@isik.edu.tr";
    public const string RoboticsManager = "deniz@isik.edu.tr";
    public const string Admin = "selin@isik.edu.tr";

    public sealed record World(int CsClub, int RoboticsClub, int StudentId, int ManagerId, int AdminId,
        int PaidEvent, int FreeEvent, int RoboticsEvent, int FullEvent, int DraftEvent, int ClosedEvent);

    public static async Task<World> SeedAsync(this TestApp app) => await app.Db(async db =>
    {
        var now = app.Now;
        var cs = new Club { Name = "Computer Science Club" };
        var robotics = new Club { Name = "Robotics Club" };

        var student = NewUser("Ayşe Demir", Student, Role.Student, "22SOFT1001");
        var other = NewUser("Burak Aydın", OtherStudent, Role.Student, "22COMP1044");
        var manager = NewUser("Can Yıldız", Manager, Role.EventManager, null, cs);
        var roboticsManager = NewUser("Deniz Kaya", RoboticsManager, Role.EventManager, null, robotics);
        var admin = NewUser("Selin Arslan", Admin, Role.Administrator, null);

        Event NewEvent(Club club, string title, decimal price, int capacity = 40, EventStatus status = EventStatus.Published,
            int startsInDays = 4) => new()
        {
            Club = club,
            Title = title,
            Description = title + " description",
            Location = "Block A",
            Price = price,
            Capacity = capacity,
            Status = status,
            StartsAt = now.AddDays(startsInDays),
            RegistrationDeadline = now.AddDays(startsInDays - 1),
            PaymentInstructions = price > 0 ? "IBAN TR00" : ""
        };

        var paid = NewEvent(cs, "Cyber Security CTF", 150);
        var free = NewEvent(cs, "Game Jam", 0, startsInDays: 6);
        var roboticsEvent = NewEvent(robotics, "Arduino Workshop", 200, startsInDays: 5);
        var full = NewEvent(cs, "Sold Out Concert", 100, capacity: 1);
        full.ReservedSeats = 1;
        var draft = NewEvent(cs, "Secret Draft", 50, status: EventStatus.Draft);
        var closed = NewEvent(cs, "Closed Talk", 0, startsInDays: 1);
        closed.RegistrationDeadline = now.AddHours(-1);

        db.AddRange(student, other, manager, roboticsManager, admin, paid, free, roboticsEvent, full, draft, closed);
        await db.SaveChangesAsync();
        return new World(cs.Id, robotics.Id, student.Id, manager.Id, admin.Id,
            paid.Id, free.Id, roboticsEvent.Id, full.Id, draft.Id, closed.Id);
    });

    private static User NewUser(string name, string email, Role role, string? number, Club? club = null)
    {
        var user = new User { FullName = name, Email = email, Role = role, StudentNumber = number, Department = "Engineering", Club = club };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        return user;
    }
}
