using IsikPass.Api.Data;
using IsikPass.Api.Domain;
using IsikPass.Api.Features.Events;
using IsikPass.Api.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IsikPass.Api.Hosting;

// Sample clubs, accounts, events and one past event with a review, for local development.
// Accounts (password Demo1234): ayse.demir@ and burak.aydin@ (students), can.yildiz@ (CS Club manager), elif.kaya@ (administrator).
public static class DemoData
{
    public const string Password = "Demo1234";

    public static async Task SeedAsync(AppDb db, IServiceProvider services)
    {
        if (await db.Users.AnyAsync()) return;
        var clock = services.GetRequiredService<Clock>();
        var hasher = services.GetRequiredService<IPasswordHasher<User>>();
        var photos = services.GetRequiredService<EventImageStore>();

        var now = clock.Now;
        DateTime Day(int days, int hour) => clock.StartOfDayUtc(clock.Today.AddDays(days)).AddHours(hour);

        var cs = new Club { Name = "Computer Science Club", Description = "Workshops, CTFs and game jams." };
        var robotics = new Club { Name = "Robotics Club", Description = "Hands-on electronics and robotics." };
        var music = new Club { Name = "Music Club", Description = "Concerts and jam sessions." };

        User NewUser(string name, string email, Role role, string? number, string? department, Club? club = null)
        {
            var user = new User { FullName = name, Email = email, Role = role, StudentNumber = number,
                Department = department, Club = club, CreatedAt = now };
            user.PasswordHash = hasher.HashPassword(user, Password);
            return user;
        }

        var ayse = NewUser("Ayşe Demir", "ayse.demir@isik.edu.tr", Role.Student, "22SOFT1001", "Software Engineering");
        var can = NewUser("Can Yıldız", "can.yildiz@isik.edu.tr", Role.EventManager, null, null, cs);
        var burak = NewUser("Burak Aydın", "burak.aydin@isik.edu.tr", Role.Student, "22COMP1044", "Computer Engineering");
        var elif = NewUser("Elif Kaya", "elif.kaya@isik.edu.tr", Role.Administrator, null, null);

        Event NewEvent(Club club, string title, string description, string location, int startDay, int startHour,
            decimal price, int capacity, string instructions = "", EventStatus status = EventStatus.Published) => new()
        {
            Club = club, Title = title, Description = description, Location = location,
            StartsAt = Day(startDay, startHour), RegistrationDeadline = Day(startDay - 1, 23),
            Price = price, Capacity = capacity, PaymentInstructions = instructions, Status = status
        };

        var ctf = NewEvent(cs, "Cyber Security CTF Night",
            "A capture-the-flag evening for beginners and experienced players. Teams of up to three. Bring your laptop.",
            "Block A, Lab 104", 4, 18, 150, 40,
            "Account holder: Işık Üniversitesi Bilgisayar Kulübü\nIBAN: TR00 0000 0000 0000 0000 0000 00\n" +
            "Write your payment code in the transfer description.\nCash: Club room B-212, weekdays 12:00–14:00.");
        var gameJam = NewEvent(cs, "Game Jam Weekend", "48 hours, one theme, your own game. Free for all students.",
            "Library Hall", 6, 10, 0, 60);
        var arduino = NewEvent(robotics, "Arduino Basics Workshop", "Learn to build your first circuit. Kits are provided.",
            "Block C, Lab 3", 5, 14, 200, 20,
            "Account holder: Işık Üniversitesi Robotik Kulübü\nIBAN: TR11 1111 1111 1111 1111 1111 11");
        var concert = NewEvent(music, "Autumn Concert Night", "Student bands on the main stage.", "Main Auditorium", 8, 19, 200, 100,
            "Account holder: Işık Üniversitesi Müzik Kulübü\nIBAN: TR22 2222 2222 2222 2222 2222 22");
        var openMic = NewEvent(music, "Open Mic (cancelled)", "This event was cancelled.", "Cafeteria", 2, 20, 0, 30,
            status: EventStatus.Cancelled);
        var gitWorkshop = NewEvent(cs, "Intro to Git Workshop", "Branches, merges and pull requests, hands-on.",
            "Block A, Lab 104", -3, 15, 0, 30);

        foreach (var (ev, photo) in new[] { (ctf, "ctf"), (gameJam, "gamejam"), (arduino, "arduino"), (concert, "concert"),
                     (openMic, "openmic"), (gitWorkshop, "git") })
        {
            await using var image = typeof(DemoData).Assembly.GetManifestResourceStream($"DemoImages.{photo}.jpg")!;
            ev.ImageFile = await photos.SaveAsync(image, CancellationToken.None);
        }

        db.AddRange(ayse, can, burak, elif, ctf, gameJam, arduino, concert, openMic, gitWorkshop);
        await db.SaveChangesAsync();

        // Burak holds a ticket for a CS event (VALID at the CS gate) and one for Robotics (INVALID there).
        await AddConfirmedAsync(db, gameJam, burak, "IP-GAME-0001", now);
        await AddConfirmedAsync(db, arduino, burak, "IP-ROBO-0002", now);

        // Both students came to the past workshop. Burak already left a review; Ayşe can still write hers.
        await AddConfirmedAsync(db, gitWorkshop, ayse, "IP-GIT0-0003", now, usedAt: gitWorkshop.StartsAt);
        await AddConfirmedAsync(db, gitWorkshop, burak, "IP-GIT0-0004", now, usedAt: gitWorkshop.StartsAt);
        db.Reviews.Add(new Review
        {
            EventId = gitWorkshop.Id, UserId = burak.Id, Rating = 5, CreatedAt = now,
            Comment = "Clear and practical. I finally understand rebasing."
        });
        await db.SaveChangesAsync();
    }

    private static async Task AddConfirmedAsync(AppDb db, Event ev, User user, string code, DateTime now, DateTime? usedAt = null)
    {
        var registration = Registration.Create(ev, user.Id, PaymentMethod.Cash, now);
        registration.Status = RegistrationStatus.Confirmed;
        registration.Ticket = new Ticket
        {
            Token = Ticket.NewToken(), Code = code, IssuedAt = now,
            Status = usedAt is null ? TicketStatus.Active : TicketStatus.Used, UsedAt = usedAt
        };
        ev.ReservedSeats++;
        db.Registrations.Add(registration);
        await db.SaveChangesAsync();
        registration.AssignPaymentCode();
        await db.SaveChangesAsync();
    }
}
