public static class SeedData
{
    public static void Run(AppDb db)
    {
        if (db.Events.Any()) return;

        var concert = new EventItem { Name = "Spring Festival Concert", Description = "Live music at the campus amphitheatre.", Location = "Amphitheatre", StartsAt = DateTime.Now.AddDays(20), Capacity = 100, Price = 150 };
        var hackathon = new EventItem { Name = "Software Club Hackathon", Description = "Game development competition.", Location = "Block B Lab", StartsAt = DateTime.Now.AddDays(25), Capacity = 2, Price = 0 };
        var drama = new EventItem { Name = "Drama Club Show", Description = "End-of-year play.", Location = "Stage", StartsAt = DateTime.Now.AddDays(30), Capacity = 50, Price = 80 };
        db.Events.AddRange(concert, hackathon, drama);
        db.SaveChanges();

        var regs = new List<Registration>
        {
            new() { EventId = concert.Id, StudentName = "Ayşe Yılmaz", StudentEmail = "student1@isikpass.local", StudentNumber = "22COMP1001", PaymentReference = "RECEIPT-1001", Status = PaymentStatus.Approved },
            new() { EventId = concert.Id, StudentName = "Mehmet Kaya", StudentEmail = "mehmet@isikpass.local", StudentNumber = "22COMP1002", PaymentReference = "RECEIPT-1002" },
            new() { EventId = concert.Id, StudentName = "Zeynep Demir", StudentEmail = "zeynep@isikpass.local", StudentNumber = "22COMP1003", PaymentReference = "RECEIPT-1003" },
            new() { EventId = concert.Id, StudentName = "Can Arslan", StudentEmail = "can@isikpass.local", StudentNumber = "22COMP1004", PaymentReference = "RECEIPT-1004", Status = PaymentStatus.Rejected, RejectReason = "The receipt was unreadable." },
            new() { EventId = hackathon.Id, StudentName = "Elif Çelik", StudentEmail = "elif@isikpass.local", StudentNumber = "22COMP1005", PaymentReference = "-", Status = PaymentStatus.Approved },
            new() { EventId = hackathon.Id, StudentName = "Burak Şahin", StudentEmail = "burak@isikpass.local", StudentNumber = "22COMP1044", PaymentReference = "-", Status = PaymentStatus.Approved }
        };
        db.Registrations.AddRange(regs);
        db.SaveChanges();

        // For easy typing in the demo, the short codes of approved registrations are fixed. Tokens are always random.
        var demoCodes = new Dictionary<string, string>
        {
            ["student1@isikpass.local"] = "IP-CONC-0001",
            ["elif@isikpass.local"] = "IP-HACK-0001",
            ["burak@isikpass.local"] = "IP-HACK-0002"
        };

        foreach (var x in regs.Where(x => x.Status == PaymentStatus.Approved))
        {
            db.Tickets.Add(new Ticket
            {
                RegistrationId = x.Id,
                EventId = x.EventId,
                Token = QrService.NewToken(),
                Code = demoCodes.TryGetValue(x.StudentEmail, out var c) ? c : QrService.NewCode()
            });
        }
        db.SaveChanges();
    }
}