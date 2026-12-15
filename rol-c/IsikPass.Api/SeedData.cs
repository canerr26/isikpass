public static class SeedData
{
    public static void Run(AppDb db)
    {
        if (db.Events.Any()) return;

        var konser = new EventItem { Name = "Bahar Şenliği Konseri", Description = "Kampüs amfisinde canlı müzik.", Location = "Amfi", StartsAt = DateTime.Now.AddDays(20), Capacity = 100, Price = 150 };
        var hackathon = new EventItem { Name = "Yazılım Kulübü Hackathon", Description = "Oyun geliştirme yarışması.", Location = "B Blok Lab", StartsAt = DateTime.Now.AddDays(25), Capacity = 2, Price = 0 };
        var tiyatro = new EventItem { Name = "Tiyatro Kulübü Gösterisi", Description = "Yıl sonu oyunu.", Location = "Sahne", StartsAt = DateTime.Now.AddDays(30), Capacity = 50, Price = 80 };
        db.Events.AddRange(konser, hackathon, tiyatro);
        db.SaveChanges();

        var regs = new List<Registration>
        {
            new() { EventId = konser.Id, StudentName = "Ayşe Yılmaz", StudentEmail = "ogrenci1@isikpass.local", PaymentReference = "DEKONT-1001", Status = PaymentStatus.Approved },
            new() { EventId = konser.Id, StudentName = "Mehmet Kaya", StudentEmail = "mehmet@isikpass.local", PaymentReference = "DEKONT-1002" },
            new() { EventId = konser.Id, StudentName = "Zeynep Demir", StudentEmail = "zeynep@isikpass.local", PaymentReference = "DEKONT-1003" },
            new() { EventId = konser.Id, StudentName = "Can Arslan", StudentEmail = "can@isikpass.local", PaymentReference = "DEKONT-1004", Status = PaymentStatus.Rejected, RejectReason = "Dekont okunamadı." },
            new() { EventId = hackathon.Id, StudentName = "Elif Çelik", StudentEmail = "elif@isikpass.local", PaymentReference = "-", Status = PaymentStatus.Approved },
            new() { EventId = hackathon.Id, StudentName = "Burak Şahin", StudentEmail = "burak@isikpass.local", PaymentReference = "-", Status = PaymentStatus.Approved }
        };
        db.Registrations.AddRange(regs);
        db.SaveChanges();

        foreach (var x in regs.Where(x => x.Status == PaymentStatus.Approved))
        {
            db.Tickets.Add(new Ticket { RegistrationId = x.Id, EventId = x.EventId, Code = QrService.NewCode() });
        }
        db.SaveChanges();
    }
}