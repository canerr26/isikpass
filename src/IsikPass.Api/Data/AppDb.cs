using IsikPass.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IsikPass.Api.Data;

public sealed class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Club> Clubs => Set<Club>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<ScanLog> ScanLogs => Set<ScanLog>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void ConfigureConventions(ModelConfigurationBuilder conventions)
    {
        conventions.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
        conventions.Properties<DateTime>().HaveConversion<UtcConverter>();
        conventions.Properties<DateTime?>().HaveConversion<UtcConverter>();
        // SQLite cannot compare or sort decimals; money values are small, so REAL is safe.
        conventions.Properties<decimal>().HaveConversion<double>();
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.HasIndex(u => u.StudentNumber).IsUnique();
        });

        model.Entity<Registration>(e =>
        {
            // At most one active registration per student and event, even under races.
            e.HasIndex(r => new { r.EventId, r.UserId }).IsUnique()
                .HasFilter($"\"Status\" IN ('{RegistrationStatus.PendingPayment}', '{RegistrationStatus.PaymentSubmitted}', '{RegistrationStatus.Confirmed}')");
            e.Property(r => r.Status).IsConcurrencyToken();
            e.HasMany(r => r.Payments).WithOne(p => p.Registration);
            e.HasOne(r => r.Ticket).WithOne(t => t.Registration).HasForeignKey<Ticket>(t => t.RegistrationId);
        });

        model.Entity<Club>().HasIndex(c => c.Name).IsUnique();

        model.Entity<Event>().Property(e => e.ReservedSeats).IsConcurrencyToken();

        model.Entity<Payment>().Property(p => p.Status).IsConcurrencyToken();

        model.Entity<Review>().HasIndex(r => new { r.EventId, r.UserId }).IsUnique();

        model.Entity<Ticket>(e =>
        {
            e.HasIndex(t => t.Token).IsUnique();
            e.HasIndex(t => t.Code).IsUnique();
            e.Property(t => t.Status).IsConcurrencyToken();
        });
    }

    // SQLite drops DateTime.Kind; every stored time is UTC.
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
