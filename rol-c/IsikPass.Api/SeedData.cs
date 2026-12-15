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
            new() { EventId = konser.Id, StudentName = "Ayşe Yılmaz", StudentEmail = "ogrenci1@isikpass.local", StudentNumber = "22COMP1001", PaymentReference = "DEKONT-1001", Status = PaymentStatus.Approved },
            new() { EventId = konser.Id, StudentName = "Mehmet Kaya", StudentEmail = "mehmet@isikpass.local", StudentNumber = "22COMP1002", PaymentReference = "DEKONT-1002" },
            new() { EventId = konser.Id, StudentName = "Zeynep Demir", StudentEmail = "zeynep@isikpass.local", StudentNumber = "22COMP1003", PaymentReference = "DEKONT-1003" },
            new() { EventId = konser.Id, StudentName = "Can Arslan", StudentEmail = "can@isikpass.local", StudentNumber = "22COMP1004", PaymentReference = "DEKONT-1004", Status = PaymentStatus.Rejected, RejectReason = "Dekont okunamadı." },
            new() { EventId = hackathon.Id, StudentName = "Elif Çelik", StudentEmail = "elif@isikpass.local", StudentNumber = "22COMP1005", PaymentReference = "-", Status = PaymentStatus.Approved },
            new() { EventId = hackathon.Id, StudentName = "Burak Şahin", StudentEmail = "burak@isikpass.local", StudentNumber = "22COMP1044", PaymentReference = "-", Status = PaymentStatus.Approved }
        };
        db.Registrations.AddRange(regs);
        db.SaveChanges();

        // Demoda kolay yazılsın diye onaylı kayıtların kısa kodları sabit. Tokenlar her zaman rastgele.
        var demoCodes = new Dictionary<string, string>
        {
            ["ogrenci1@isikpass.local"] = "IP-CONC-0001",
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