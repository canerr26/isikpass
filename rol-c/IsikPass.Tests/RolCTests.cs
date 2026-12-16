using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class RolCTests
{
    // Her test için bellekte geçici bir veritabanı açar, örnek verileri yükler, bitince kapatır.
    private sealed class TestDb : IDisposable
    {
        private readonly SqliteConnection _conn;
        public AppDb Db { get; }

        public TestDb()
        {
            _conn = new SqliteConnection("DataSource=:memory:");
            _conn.Open();
            var options = new DbContextOptionsBuilder<AppDb>().UseSqlite(_conn).Options;
            Db = new AppDb(options);
            Db.Database.EnsureCreated();
            SeedData.Run(Db);
        }

        public void Dispose()
        {
            Db.Dispose();
            _conn.Dispose();
        }
    }

    private static Task<Ticket> DemoTicket(AppDb db, string code = "IP-CONC-0001")
    {
        return db.Tickets.AsNoTracking().FirstAsync(t => t.Code == code);
    }

    // ===== QR ve kod üretimi =====

    [Fact]
    public void Token_43_karakter_ve_URL_guvenlidir()
    {
        var token = QrService.NewToken();
        Assert.Equal(43, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
    }

    [Fact]
    public void Tokenlar_benzersizdir()
    {
        var set = new HashSet<string>();
        for (int i = 0; i < 1000; i++)
            Assert.True(set.Add(QrService.NewToken()));
    }

    [Fact]
    public void Kisa_kod_IP_XXXX_XXXX_bicimindedir()
    {
        for (int i = 0; i < 200; i++)
            Assert.Matches("^IP-[0-9A-F]{4}-[0-9A-F]{4}$", QrService.NewCode());
    }

    [Fact]
    public void Qr_gecerli_bir_png_resmi_olur()
    {
        var png = QrService.ToPng(QrService.NewToken());
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Bos_tokenla_qr_uretilemez(string token)
    {
        Assert.Throws<ArgumentException>(() => QrService.ToPng(token));
    }

    // ===== Etkinlik kuralları =====

    [Fact]
    public void Gecmis_tarihli_yeni_etkinlik_reddedilir()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(-1), 10, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Gecmis_tarihli_etkinlik_duzenlemede_kabul_edilir()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(-1), 10, 0);
        Assert.Null(EventRules.Check(input, false));
    }

    [Fact]
    public void Kapasite_sifir_reddedilir()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 0, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Negatif_ucret_reddedilir()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 10, -5);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Bos_etkinlik_adi_reddedilir()
    {
        var input = new EventInput("   ", null, null, DateTime.Now.AddDays(1), 10, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Gecerli_etkinlik_kabul_edilir()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 10, 50);
        Assert.Null(EventRules.Check(input, true));
    }

    // ===== Bilet oluşturma ve veritabanı kuralları =====

    [Fact]
    public async Task Yeni_bilet_token_ve_benzersiz_kod_alir()
    {
        using var t = new TestDb();
        var db = t.Db;
        var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Status == PaymentStatus.Pending);

        var ticket = await TicketService.CreateAsync(db, reg.Id, reg.EventId);

        Assert.Equal(reg.Id, ticket.RegistrationId);
        Assert.Equal(reg.EventId, ticket.EventId);
        Assert.Equal(TicketStatus.Active, ticket.Status);
        Assert.Null(ticket.UsedAt);
        Assert.Equal(43, ticket.Token.Length);
        Assert.Matches("^IP-[0-9A-F]{4}-[0-9A-F]{4}$", ticket.Code);
    }

    [Fact]
    public async Task Demo_verisinde_sadece_onayli_kayitlarin_bileti_var()
    {
        using var t = new TestDb();
        var db = t.Db;

        Assert.Equal(3, await db.Tickets.CountAsync());
        var notApproved = await db.Registrations.AsNoTracking()
            .Where(r => r.Status != PaymentStatus.Approved)
            .Select(r => r.Id)
            .ToListAsync();
        Assert.NotEmpty(notApproved);
        Assert.False(await db.Tickets.AnyAsync(x => notApproved.Contains(x.RegistrationId)));
    }

    [Fact]
    public async Task Ayni_kayda_ikinci_bilet_eklenemez()
    {
        using var t = new TestDb();
        var db = t.Db;
        var existing = await DemoTicket(db);

        db.Tickets.Add(new Ticket
        {
            RegistrationId = existing.RegistrationId,
            EventId = existing.EventId,
            Token = QrService.NewToken(),
            Code = QrService.NewCode()
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Ayni_kisa_kod_iki_bilette_olamaz()
    {
        using var t = new TestDb();
        var db = t.Db;
        var existing = await DemoTicket(db);
        var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Status == PaymentStatus.Pending);

        db.Tickets.Add(new Ticket
        {
            RegistrationId = reg.Id,
            EventId = reg.EventId,
            Token = QrService.NewToken(),
            Code = existing.Code
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ===== Kapıda doğrulama =====

    [Fact]
    public async Task Bilet_sadece_bir_kez_gecer()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        var first = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);
        var second = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);

        Assert.Equal(ValidateResults.Valid, first.Result);
        Assert.Equal("Ayşe Yılmaz", first.Name);
        Assert.Equal("22COMP1001", first.StudentNumber);
        Assert.Null(first.FirstUsedAt);

        Assert.Equal(ValidateResults.AlreadyUsed, second.Result);
        Assert.Equal("Ayşe Yılmaz", second.Name);
        Assert.Equal("22COMP1001", second.StudentNumber);
        Assert.NotNull(second.FirstUsedAt);
    }

    [Fact]
    public async Task Gecen_bilet_Used_olur_ve_okutma_saati_yazilir()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);
        var stored = await db.Tickets.AsNoTracking().FirstAsync(x => x.Id == ticket.Id);

        Assert.Equal(TicketStatus.Used, stored.Status);
        Assert.NotNull(stored.UsedAt);
    }

    [Fact]
    public async Task Ikinci_okutmada_ilk_okutma_saati_korunur()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);
        var stored = await db.Tickets.AsNoTracking().FirstAsync(x => x.Id == ticket.Id);
        var second = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);
        var storedAfter = await db.Tickets.AsNoTracking().FirstAsync(x => x.Id == ticket.Id);

        Assert.Equal(stored.UsedAt, second.FirstUsedAt);
        Assert.Equal(stored.UsedAt, storedAfter.UsedAt);
    }

    [Fact]
    public async Task QR_tokeniyle_de_dogrulanir()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        var result = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Token);

        Assert.Equal(ValidateResults.Valid, result.Result);
    }

    [Theory]
    [InlineData("IP-CONC-0001")]
    [InlineData("ip-conc-0001")]
    [InlineData("  IP-CONC-0001  ")]
    public async Task Kisa_kod_buyuk_kucuk_harf_ve_bosluktan_etkilenmez(string typed)
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        var result = await TicketService.ValidateAsync(db, ticket.EventId, typed);

        Assert.Equal(ValidateResults.Valid, result.Result);
    }

    [Fact]
    public async Task Baska_etkinlikte_okutulan_bilet_INVALID_olur_ve_yanmaz()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);
        var other = await db.Events.AsNoTracking().FirstAsync(e => e.Id != ticket.EventId);

        var wrong = await TicketService.ValidateAsync(db, other.Id, ticket.Code);
        var stored = await db.Tickets.AsNoTracking().FirstAsync(x => x.Id == ticket.Id);
        var right = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);

        Assert.Equal(ValidateResults.Invalid, wrong.Result);
        Assert.Null(wrong.Name);
        Assert.Null(wrong.StudentNumber);
        Assert.Equal(TicketStatus.Active, stored.Status);
        Assert.Equal(ValidateResults.Valid, right.Result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("yok-boyle-bir-kod")]
    [InlineData("IP-0000-0000")]
    public async Task Bos_ya_da_tanimsiz_kod_INVALID_olur(string? input)
    {
        using var t = new TestDb();
        var db = t.Db;
        var anyEvent = await db.Events.AsNoTracking().FirstAsync();

        var result = await TicketService.ValidateAsync(db, anyEvent.Id, input);

        Assert.Equal(ValidateResults.Invalid, result.Result);
    }

    [Fact]
    public async Task Iptal_edilmis_bilet_INVALID_olur()
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);
        await db.Tickets
            .Where(x => x.Id == ticket.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, TicketStatus.Void));

        var result = await TicketService.ValidateAsync(db, ticket.EventId, ticket.Code);

        Assert.Equal(ValidateResults.Invalid, result.Result);
    }

    [Fact]
    public async Task Ayni_anda_okutulan_bilet_yalnizca_bir_kez_gecer()
    {
        // Gerçek bir dosya veritabanı gerekir: aynı anda birden çok bağlantı açılıyor.
        var path = Path.Combine(Path.GetTempPath(), "isikpass-test-" + Guid.NewGuid().ToString("N") + ".db");
        var connectionString = "Data Source=" + path + ";Pooling=False";
        DbContextOptions<AppDb> NewOptions() => new DbContextOptionsBuilder<AppDb>().UseSqlite(connectionString).Options;

        try
        {
            int eventId;
            string code;
            using (var setup = new AppDb(NewOptions()))
            {
                setup.Database.EnsureCreated();
                SeedData.Run(setup);
                var ticket = setup.Tickets.AsNoTracking().First(x => x.Code == "IP-CONC-0001");
                eventId = ticket.EventId;
                code = ticket.Code;
            }

            var tasks = Enumerable.Range(0, 6).Select(async _ =>
            {
                using var db = new AppDb(NewOptions());
                return await TicketService.ValidateAsync(db, eventId, code);
            }).ToArray();
            var results = await Task.WhenAll(tasks);

            Assert.Equal(1, results.Count(r => r.Result == ValidateResults.Valid));
            Assert.Equal(5, results.Count(r => r.Result == ValidateResults.AlreadyUsed));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { File.Delete(path); } catch { }
        }
    }

    // ===== Sözleşmedeki cevap biçimi =====

    [Fact]
    public void Dogrulama_cevabi_JSON_olarak_sozlesmedeki_alanlari_tasir()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var invalid = JsonSerializer.Serialize(new ValidateResult(ValidateResults.Invalid), options);
        var valid = JsonSerializer.Serialize(new ValidateResult(ValidateResults.Valid, "Ayse", "22COMP1001"), options);
        var used = JsonSerializer.Serialize(
            new ValidateResult(ValidateResults.AlreadyUsed, "Ayse", "22COMP1001", new DateTime(2026, 12, 15, 17, 41, 45)),
            options);

        Assert.Equal("{\"result\":\"INVALID\"}", invalid);
        Assert.Equal("{\"result\":\"VALID\",\"name\":\"Ayse\",\"studentNumber\":\"22COMP1001\"}", valid);
        Assert.Equal(
            "{\"result\":\"ALREADY_USED\",\"name\":\"Ayse\",\"studentNumber\":\"22COMP1001\",\"firstUsedAt\":\"2026-12-15T17:41:45\"}",
            used);
    }
}