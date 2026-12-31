using D9bolic.PlanningPoker.API.Entities;
using Microsoft.EntityFrameworkCore;

namespace D9bolic.PlanningPoker.API.DataAccess;

public class PlanningPokerDbContext : DbContext
{
    public PlanningPokerDbContext(DbContextOptions<PlanningPokerDbContext> options)
        : base(options)
    {
    }

    public DbSet<Ticket> Tickets { get; set; } = null!;

    public DbSet<TShirtSize> TShirtSizes { get; set; } = null!;

    public DbSet<TicketEstimation> TicketEstimations { get; set; } = default!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>()
            .ToTable("Ticket")
            .HasKey(t => t.Id);

        modelBuilder.Entity<Ticket>()
            .Property(t => t.JiraTicketId)
            .HasMaxLength(50)
            .IsRequired();

        modelBuilder.Entity<Ticket>()
            .Property(t => t.JiraTicketKey)
            .HasMaxLength(50)
            .IsRequired()
            .HasDefaultValue(string.Empty);

        modelBuilder.Entity<Ticket>()
            .Property(t => t.JiraTicketName)
            .HasMaxLength(500)
            .IsRequired();

        modelBuilder.Entity<Ticket>()
            .Property(t => t.JiraTicketPriority)
            .HasMaxLength(50)
            .IsRequired();

        modelBuilder.Entity<Ticket>()
            .Property(t => t.Estimation)
            .HasMaxLength(50)
            .IsRequired(false);

        // Mirrors the UNIQUE constraint in the SQL DDL.
        modelBuilder.Entity<Ticket>()
            .HasIndex(t => t.JiraTicketId)
            .IsUnique();

        modelBuilder.Entity<TShirtSize>()
            .ToTable("TShirtSize")
            .HasKey(s => s.Id);

        modelBuilder.Entity<TShirtSize>()
            .Property(s => s.Name)
            .HasMaxLength(20)
            .IsRequired();

        modelBuilder.Entity<TShirtSize>()
            .Property(s => s.DisplayName)
            .HasMaxLength(100)
            .IsRequired();

        modelBuilder.Entity<TicketEstimation>()
            .ToTable("TicketEstimation")
            .HasKey(e => e.Id);

        modelBuilder.Entity<TicketEstimation>()
            .Property(e => e.Value)
            .HasMaxLength(50)
            .IsRequired(false);

        modelBuilder.Entity<TicketEstimation>()
            .HasIndex(e => e.TicketId)
            .HasDatabaseName("IX_TicketEstimation_TicketId");
    }
}
