using Microsoft.EntityFrameworkCore;

const string AdminKey = "isikpass-demo-2026";

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppDb>(o => o.UseSqlite("Data Source=isikpass.db"));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var seedDb = scope.ServiceProvider.GetRequiredService<AppDb>();
    seedDb.Database.EnsureCreated();
    SeedData.Run(seedDb);
}

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();

// ===== Student endpoints (public) =====

app.MapGet("/api/events", async (AppDb db) =>
{
    var events = await db.Events.AsNoTracking().OrderBy(e => e.StartsAt).ToListAsync();
    var counts = await db.Registrations.AsNoTracking()
        .Where(r => r.Status != PaymentStatus.Rejected)
        .GroupBy(r => r.EventId)
        .Select(g => new { EventId = g.Key, Count = g.Count() })
        .ToListAsync();

    return events.Select(e => new
    {
        e.Id, e.Name, e.Description, e.Location, e.StartsAt, e.Capacity, e.Price,
        Taken = counts.FirstOrDefault(c => c.EventId == e.Id)?.Count ?? 0
    });
});

app.MapPost("/api/events/{id:int}/register", async (int id, RegisterRequest req, AppDb db) =>
{
    var ev = await db.Events.FindAsync(id);
    if (ev is null) return Results.NotFound(new { message = "Event not found." });
    if (string.IsNullOrWhiteSpace(req.StudentName) || string.IsNullOrWhiteSpace(req.StudentEmail))
        return Results.BadRequest(new { message = "Name and e-mail are required." });

    var email = req.StudentEmail.Trim().ToLowerInvariant();

    var already = await db.Registrations.AnyAsync(r => r.EventId == id && r.StudentEmail == email && r.Status != PaymentStatus.Rejected);
    if (already) return Results.Conflict(new { message = "You are already registered for this event." });

    var taken = await db.Registrations.CountAsync(r => r.EventId == id && r.Status != PaymentStatus.Rejected);
    if (taken >= ev.Capacity) return Results.Conflict(new { message = "The event is full." });

    var reg = new Registration
    {
        EventId = id,
        StudentName = req.StudentName.Trim(),
        StudentEmail = email,
        StudentNumber = req.StudentNumber?.Trim() ?? "",
        PaymentReference = req.PaymentReference?.Trim() ?? ""
    };
    db.Registrations.Add(reg);
    await db.SaveChangesAsync();
    return Results.Ok(new { reg.Id, reg.Status });
});

app.MapGet("/api/me/tickets", async (string email, AppDb db) =>
{
    var mail = email.Trim().ToLowerInvariant();
    var regs = await db.Registrations.AsNoTracking()
        .Where(r => r.StudentEmail == mail)
        .OrderByDescending(r => r.Id)
        .ToListAsync();

    var result = new List<object>();
    foreach (var reg in regs)
    {
        var ev = await db.Events.AsNoTracking().FirstAsync(x => x.Id == reg.EventId);
        var ticket = await db.Tickets.AsNoTracking()
            .FirstOrDefaultAsync(t => t.RegistrationId == reg.Id);
        result.Add(new
        {
            reg.Id, reg.Status, reg.RejectReason, EventName = ev.Name, ev.StartsAt,
            TicketId = ticket?.Id,
            TicketCode = ticket?.Code,
            TicketStatus = ticket?.Status
        });
    }
    return Results.Ok(result);
});

// Contract: GET /api/tickets/{id}/qr.png -> the QR contains the secret token, not the short code.
app.MapGet("/api/tickets/{id:int}/qr.png", async (int id, AppDb db) =>
{
    var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
    if (ticket is null) return Results.NotFound();
    return Results.File(QrService.ToPng(ticket.Token), "image/png");
});

// Contract: GET /api/tickets/{id} -> ticket details (the token is deliberately not returned, it is only embedded in the QR image).
app.MapGet("/api/tickets/{id:int}", async (int id, AppDb db) =>
{
    var ticket = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
    if (ticket is null) return Results.NotFound(new { message = "Ticket not found." });

    var reg = await db.Registrations.AsNoTracking().FirstAsync(r => r.Id == ticket.RegistrationId);
    var ev = await db.Events.AsNoTracking().FirstAsync(e => e.Id == ticket.EventId);

    return Results.Ok(new
    {
        ticketId = ticket.Id,
        holder = new { fullName = reg.StudentName, studentNumber = reg.StudentNumber },
        @event = new { eventId = ev.Id, title = ev.Name, clubName = "Işık Clubs", startDateTime = ev.StartsAt, location = ev.Location },
        ticketCode = ticket.Code,
        status = ticket.Status,
        usedAt = ticket.UsedAt,
        issuedAt = ticket.IssuedAt
    });
});

// Contract: POST /api/events/{id}/validate (event manager). Requires X-Admin-Key in the demo.
app.MapPost("/api/events/{id:int}/validate", async (int id, ValidateRequest req, AppDb db, HttpContext http) =>
{
    if (http.Request.Headers["X-Admin-Key"].ToString() != AdminKey) return Results.Unauthorized();
    var result = await TicketService.ValidateAsync(db, id, req.TokenOrCode);
    return Results.Ok(result);
});

// ===== Admin endpoints (require the X-Admin-Key header) =====

var admin = app.MapGroup("/api/admin");
admin.AddEndpointFilter(async (ctx, next) =>
{
    var key = ctx.HttpContext.Request.Headers["X-Admin-Key"].ToString();
    if (key != AdminKey) return Results.Unauthorized();
    return await next(ctx);
});

admin.MapPost("/events", async (EventInput input, AppDb db) =>
{
    var error = EventRules.Check(input, true);
    if (error is not null) return Results.BadRequest(new { message = error });

    var ev = new EventItem
    {
        Name = input.Name.Trim(),
        Description = input.Description ?? "",
        Location = input.Location ?? "",
        StartsAt = input.StartsAt,
        Capacity = input.Capacity,
        Price = input.Price
    };
    db.Events.Add(ev);
    await db.SaveChangesAsync();
    return Results.Ok(new { ev.Id });
});

admin.MapPut("/events/{id:int}", async (int id, EventInput input, AppDb db) =>
{
    var ev = await db.Events.FindAsync(id);
    if (ev is null) return Results.NotFound(new { message = "Event not found." });

    var error = EventRules.Check(input, false);
    if (error is not null) return Results.BadRequest(new { message = error });

    var taken = await db.Registrations.CountAsync(r => r.EventId == id && r.Status != PaymentStatus.Rejected);
    if (input.Capacity < taken)
        return Results.BadRequest(new { message = $"This event has {taken} registrations, so the capacity cannot go below that." });

    ev.Name = input.Name.Trim();
    ev.Description = input.Description ?? "";
    ev.Location = input.Location ?? "";
    ev.StartsAt = input.StartsAt;
    ev.Capacity = input.Capacity;
    ev.Price = input.Price;
    await db.SaveChangesAsync();
    return Results.Ok(new { ev.Id });
});

admin.MapGet("/payments", async (string? status, AppDb db) =>
{
    var wanted = string.IsNullOrWhiteSpace(status) ? PaymentStatus.Pending : status;
    var regs = await db.Registrations.AsNoTracking()
        .Where(r => r.Status == wanted)
        .OrderBy(r => r.CreatedAt)
        .ToListAsync();
    var names = await db.Events.AsNoTracking().ToDictionaryAsync(e => e.Id, e => e.Name);

    return Results.Ok(regs.Select(r => new
    {
        r.Id, r.StudentName, r.StudentEmail, r.PaymentReference, r.Status, r.CreatedAt,
        EventName = names.TryGetValue(r.EventId, out var n) ? n : "?"
    }));
});

admin.MapPost("/payments/{id:int}/approve", async (int id, AppDb db) =>
{
    var reg = await db.Registrations.FindAsync(id);
    if (reg is null) return Results.NotFound(new { message = "Registration not found." });
    if (reg.Status == PaymentStatus.Rejected)
        return Results.Conflict(new { message = "A rejected payment cannot be approved." });

    var hasTicket = await db.Tickets.AnyAsync(t => t.RegistrationId == id);
    if (!hasTicket)
        db.Tickets.Add(await TicketService.CreateAsync(db, id, reg.EventId));

    reg.Status = PaymentStatus.Approved;
    reg.RejectReason = null;
    await db.SaveChangesAsync(); // approval + ticket are written together: either both happen or neither
    return Results.Ok(new { reg.Id, reg.Status });
});

admin.MapPost("/payments/{id:int}/reject", async (int id, RejectRequest req, AppDb db) =>
{
    var reg = await db.Registrations.FindAsync(id);
    if (reg is null) return Results.NotFound(new { message = "Registration not found." });
    if (reg.Status == PaymentStatus.Approved)
        return Results.Conflict(new { message = "An approved payment cannot be rejected." });

    reg.Status = PaymentStatus.Rejected;
    reg.RejectReason = string.IsNullOrWhiteSpace(req.Reason) ? "No reason given." : req.Reason.Trim();
    await db.SaveChangesAsync();
    return Results.Ok(new { reg.Id, reg.Status });
});

admin.MapGet("/events/{id:int}/participants", async (int id, AppDb db) =>
{
    var ev = await db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
    if (ev is null) return Results.NotFound(new { message = "Event not found." });

    var regs = await db.Registrations.AsNoTracking()
        .Where(r => r.EventId == id && r.Status == PaymentStatus.Approved)
        .OrderBy(r => r.StudentName)
        .ToListAsync();
    var tickets = await db.Tickets.AsNoTracking().Where(t => t.EventId == id).ToListAsync();

    var rows = regs.Select(r =>
    {
        var t = tickets.FirstOrDefault(x => x.RegistrationId == r.Id);
        return new { r.StudentName, r.StudentEmail, r.StudentNumber, Entered = t?.UsedAt != null, UsedAt = t?.UsedAt };
    }).ToList();

    return Results.Ok(new { ev.Name, Total = rows.Count, Entered = rows.Count(x => x.Entered), Participants = rows });
});

app.Run();