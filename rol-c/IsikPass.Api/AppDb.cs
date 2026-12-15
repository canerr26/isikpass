using Microsoft.EntityFrameworkCore;

public class AppDb : DbContext
{
    public AppDb(DbContextOptions<AppDb> options) : base(options) { }

    public DbSet<EventItem> Events => Set<EventItem>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<Ticket> Tickets => Set<Ticket>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>().HasIndex(t => t.Token).IsUnique();
        modelBuilder.Entity<Ticket>().HasIndex(t => t.Code).IsUnique();
        modelBuilder.Entity<Ticket>().HasIndex(t => t.RegistrationId).IsUnique();
    }
}