using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class RolCTests
{
    // Opens a temporary in-memory database for each test, loads the seed data and closes it afterwards.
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

    // ===== QR and code generation =====

    [Fact]
    public void Token_is_43_chars_and_url_safe()
    {
        var token = QrService.NewToken();
        Assert.Equal(43, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
    }

    [Fact]
    public void Tokens_are_unique()
    {
        var set = new HashSet<string>();
        for (int i = 0; i < 1000; i++)
            Assert.True(set.Add(QrService.NewToken()));
    }

    [Fact]
    public void Short_code_has_IP_XXXX_XXXX_format()
    {
        for (int i = 0; i < 200; i++)
            Assert.Matches("^IP-[0-9A-F]{4}-[0-9A-F]{4}$", QrService.NewCode());
    }

    [Fact]
    public void Qr_is_a_valid_png_image()
    {
        var png = QrService.ToPng(QrService.NewToken());
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Qr_cannot_be_made_from_empty_token(string token)
    {
        Assert.Throws<ArgumentException>(() => QrService.ToPng(token));
    }

    // ===== Event rules =====

    [Fact]
    public void New_event_in_the_past_is_rejected()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(-1), 10, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Past_event_is_accepted_when_edited()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(-1), 10, 0);
        Assert.Null(EventRules.Check(input, false));
    }

    [Fact]
    public void Zero_capacity_is_rejected()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 0, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Negative_price_is_rejected()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 10, -5);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Empty_event_name_is_rejected()
    {
        var input = new EventInput("   ", null, null, DateTime.Now.AddDays(1), 10, 0);
        Assert.NotNull(EventRules.Check(input, true));
    }

    [Fact]
    public void Valid_event_is_accepted()
    {
        var input = new EventInput("Test", null, null, DateTime.Now.AddDays(1), 10, 50);
        Assert.Null(EventRules.Check(input, true));
    }

    // ===== Ticket creation and database rules =====

    [Fact]
    public async Task New_ticket_gets_token_and_unique_code()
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
    public async Task Seed_data_has_tickets_only_for_approved_registrations()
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
    public async Task Second_ticket_for_same_registration_is_rejected()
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
    public async Task Same_short_code_cannot_be_on_two_tickets()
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

    // ===== Validation at the gate =====

    [Fact]
    public async Task Ticket_passes_only_once()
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
    public async Task Passed_ticket_becomes_Used_and_scan_time_is_stored()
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
    public async Task Second_scan_keeps_first_scan_time()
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
    public async Task Ticket_is_also_validated_by_QR_token()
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
    public async Task Short_code_ignores_case_and_spaces(string typed)
    {
        using var t = new TestDb();
        var db = t.Db;
        var ticket = await DemoTicket(db);

        var result = await TicketService.ValidateAsync(db, ticket.EventId, typed);

        Assert.Equal(ValidateResults.Valid, result.Result);
    }

    [Fact]
    public async Task Ticket_scanned_at_another_event_is_INVALID_and_not_burned()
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
    [InlineData("no-such-code")]
    [InlineData("IP-0000-0000")]
    public async Task Empty_or_unknown_code_is_INVALID(string? input)
    {
        using var t = new TestDb();
        var db = t.Db;
        var anyEvent = await db.Events.AsNoTracking().FirstAsync();

        var result = await TicketService.ValidateAsync(db, anyEvent.Id, input);

        Assert.Equal(ValidateResults.Invalid, result.Result);
    }

    [Fact]
    public async Task Void_ticket_is_INVALID()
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
    public async Task Ticket_scanned_at_the_same_time_passes_only_once()
    {
        // A real file database is needed: several connections are opened at the same time.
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

    // ===== Response format from the contract =====

    [Fact]
    public void Validation_response_JSON_has_the_contract_fields()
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