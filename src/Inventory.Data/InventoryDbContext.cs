using Inventory.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    private const string CaseInsensitive = "SQL_Latin1_General_CP1_CI_AS";

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            user.Property(item => item.DisplayName).HasMaxLength(100);
            user.Property(item => item.UserName).HasMaxLength(50);
            user.Property(item => item.Email).HasMaxLength(254);
            user.HasIndex(item => item.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique().HasFilter("[NormalizedEmail] IS NOT NULL");
        });

        builder.Entity<AppRole>(role =>
        {
            role.Property(item => item.Name).HasMaxLength(50);
            role.Property(item => item.Description).HasMaxLength(200);
            role.HasData(
                new AppRole
                {
                    Id = Guid.Parse("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a01"),
                    Name = AppRole.Administrator,
                    NormalizedName = "ADMINISTRATOR",
                    Description = "Administración completa del sistema",
                    ConcurrencyStamp = "8b7f4f0e-3c55-4c33-9d0c-6f0e9f2b1a01"
                },
                new AppRole
                {
                    Id = Guid.Parse("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a02"),
                    Name = AppRole.User,
                    NormalizedName = "USER",
                    Description = "Consulta del inventario",
                    ConcurrencyStamp = "8b7f4f0e-3c55-4c33-9d0c-6f0e9f2b1a02"
                });
        });

        builder.Entity<Category>(category =>
        {
            category.Property(item => item.Name).HasMaxLength(100).UseCollation(CaseInsensitive);
            category.HasIndex(item => item.Name).IsUnique();
        });

        builder.Entity<Part>(part =>
        {
            part.Property(item => item.Code).HasMaxLength(50).UseCollation(CaseInsensitive);
            part.Property(item => item.Name).HasMaxLength(200);
            part.Property(item => item.Description).HasMaxLength(500);
            part.Property(item => item.Unit).HasMaxLength(50);
            part.Property(item => item.Location).HasMaxLength(200);
            part.HasIndex(item => item.Code).IsUnique();
            part.HasIndex(item => item.Name);
            part.HasOne(item => item.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            part.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Parts_Stock", "[Stock] >= 0");
                table.HasCheckConstraint("CK_Parts_MinimumStock", "[MinimumStock] >= 0");
            });
        });

        builder.Entity<Vehicle>(vehicle =>
        {
            vehicle.Property(item => item.Plate).HasMaxLength(20).UseCollation(CaseInsensitive);
            vehicle.Property(item => item.InternalNumber).HasMaxLength(50);
            vehicle.Property(item => item.Brand).HasMaxLength(100);
            vehicle.Property(item => item.Model).HasMaxLength(100);
            vehicle.HasIndex(item => item.Plate).IsUnique();
        });

        builder.Entity<WorkOrder>(order =>
        {
            order.Property(item => item.Description).HasMaxLength(500);
            order.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
            order.HasIndex(item => new { item.Status, item.CreatedAt });
            order.HasOne(item => item.Vehicle).WithMany().OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.CreatedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<StockMovement>(movement =>
        {
            movement.Property(item => item.Type).HasConversion<string>().HasMaxLength(20);
            movement.Property(item => item.Reason).HasMaxLength(500);
            movement.HasIndex(item => new { item.PartId, item.CreatedAt });
            movement.HasIndex(item => item.CreatedAt);
            movement.HasIndex(item => item.ReversesId).IsUnique().HasFilter("[ReversesId] IS NOT NULL");
            movement.HasOne(item => item.Part).WithMany().OnDelete(DeleteBehavior.Restrict);
            movement.HasOne(item => item.WorkOrder).WithMany().OnDelete(DeleteBehavior.Restrict);
            movement.HasOne(item => item.Reverses).WithOne().HasForeignKey<StockMovement>(item => item.ReversesId).OnDelete(DeleteBehavior.Restrict);
            movement.HasOne(item => item.User).WithMany().OnDelete(DeleteBehavior.Restrict);
            movement.ToTable(table => table.HasCheckConstraint("CK_StockMovements_Quantity", "[Quantity] <> 0"));
        });
    }
}
