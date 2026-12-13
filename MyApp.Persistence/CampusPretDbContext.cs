using Microsoft.EntityFrameworkCore;

namespace CampusPret.Persistence;

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ICollection<Equipment> Equipment { get; } = new List<Equipment>();
}

public sealed class Location
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ICollection<Equipment> Equipment { get; } = new List<Equipment>();
}

public sealed class Equipment
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int LocationId { get; set; }
    public Location Location { get; set; } = null!;
    public ICollection<Loan> Loans { get; } = new List<Loan>();
}

public sealed class UserProfile
{
    public string Subject { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public ICollection<Loan> Loans { get; } = new List<Loan>();
}

public sealed class Loan
{
    public int Id { get; set; }
    public int EquipmentId { get; set; }
    public Equipment Equipment { get; set; } = null!;
    public string BorrowerSubject { get; set; } = "";
    public UserProfile Borrower { get; set; } = null!;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class CampusPretDbContext(DbContextOptions<CampusPretDbContext> options)
    : DbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Equipment> Equipment => Set<Equipment>();
    public DbSet<UserProfile> Users => Set<UserProfile>();
    public DbSet<Loan> Loans => Set<Loan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder
            .Entity<Category>()
            .Property(category => category.Name)
            .HasMaxLength(80)
            .IsRequired();
        modelBuilder
            .Entity<Location>()
            .Property(location => location.Name)
            .HasMaxLength(120)
            .IsRequired();
        modelBuilder.Entity<Equipment>(equipment =>
        {
            equipment.Property(item => item.Name).HasMaxLength(120).IsRequired();
            equipment.Property(item => item.Description).HasMaxLength(1000).IsRequired();
            equipment
                .HasOne(item => item.Category)
                .WithMany(category => category.Equipment)
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            equipment
                .HasOne(item => item.Location)
                .WithMany(location => location.Equipment)
                .HasForeignKey(item => item.LocationId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<UserProfile>(user =>
        {
            user.HasKey(profile => profile.Subject);
            user.Property(profile => profile.Subject).HasMaxLength(200);
            user.Property(profile => profile.DisplayName).HasMaxLength(200).IsRequired();
            user.Property(profile => profile.Email).HasMaxLength(320).IsRequired();
        });
        modelBuilder.Entity<Loan>(loan =>
        {
            loan.Property(item => item.Status).HasMaxLength(24).IsRequired();
            loan.HasOne(item => item.Equipment)
                .WithMany(equipment => equipment.Loans)
                .HasForeignKey(item => item.EquipmentId)
                .OnDelete(DeleteBehavior.Restrict);
            loan.HasOne(item => item.Borrower)
                .WithMany(user => user.Loans)
                .HasForeignKey(item => item.BorrowerSubject)
                .OnDelete(DeleteBehavior.Restrict);
            loan.HasIndex(item => new
            {
                item.EquipmentId,
                item.StartsAt,
                item.EndsAt,
            });
        });
    }
}
