using Inventory.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options, RequestContext? request = null)
    : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    private const string CaseInsensitive = "SQL_Latin1_General_CP1_CI_AS";
    public const int InitialBranchId = 1;

    private int? CurrentBranchId => request?.BranchId;

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Part> Parts => Set<Part>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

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
                },
                SeedRole("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a03", AppRole.Manager, "Gerencia: todas las gestiones y locales"),
                SeedRole("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a04", AppRole.StoreKeeper, "Encargado de pañol: catálogo y stock"),
                SeedRole("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a05", AppRole.WorkshopChief, "Jefe de taller: vehículos, órdenes y clientes"),
                SeedRole("6f1c2a1e-58a4-4c4f-9a39-0b3f7f5d2a06", AppRole.Mechanic, "Mecánico: salidas de stock y avance de órdenes"));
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
            part.Property(item => item.BranchId).HasDefaultValue(InitialBranchId);
            part.HasIndex(item => new { item.BranchId, item.Code }).IsUnique();
            part.HasIndex(item => item.Name);
            part.HasOne(item => item.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            part.HasOne(item => item.Branch).WithMany().OnDelete(DeleteBehavior.Restrict);
            part.HasQueryFilter(item => item.BranchId == CurrentBranchId);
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
            vehicle.Property(item => item.BranchId).HasDefaultValue(InitialBranchId);
            vehicle.HasOne(item => item.Branch).WithMany().OnDelete(DeleteBehavior.Restrict);
            vehicle.HasOne(item => item.Client).WithMany().OnDelete(DeleteBehavior.Restrict);
            vehicle.HasQueryFilter(item => item.BranchId == CurrentBranchId);
        });

        builder.Entity<WorkOrder>(order =>
        {
            order.Property(item => item.Description).HasMaxLength(500);
            order.Property(item => item.Status).HasConversion<string>().HasMaxLength(20);
            order.HasIndex(item => new { item.Status, item.CreatedAt });
            order.HasOne(item => item.Vehicle).WithMany().OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.CreatedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.ClosedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
            order.HasOne(item => item.StartedBy).WithMany().OnDelete(DeleteBehavior.Restrict);
            order.HasQueryFilter(item => item.Vehicle.BranchId == CurrentBranchId);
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
            movement.HasQueryFilter(item => item.Part.BranchId == CurrentBranchId);
        });

        builder.Entity<Company>(company =>
        {
            company.Property(item => item.Name).HasMaxLength(100).UseCollation(CaseInsensitive);
            company.HasIndex(item => item.Name).IsUnique();
            company.HasData(new Company { Id = 1, Name = "Empresa inicial" });
        });

        builder.Entity<Branch>(branch =>
        {
            branch.Property(item => item.Name).HasMaxLength(100).UseCollation(CaseInsensitive);
            branch.Property(item => item.Address).HasMaxLength(200);
            branch.HasIndex(item => new { item.CompanyId, item.Name }).IsUnique();
            branch.HasOne(item => item.Company).WithMany().OnDelete(DeleteBehavior.Restrict);
            branch.HasData(new Branch { Id = InitialBranchId, CompanyId = 1, Name = "Local inicial" });
        });

        builder.Entity<UserBranch>(link =>
        {
            link.HasKey(item => new { item.UserId, item.BranchId });
            link.HasOne<AppUser>().WithMany().HasForeignKey(item => item.UserId).OnDelete(DeleteBehavior.Cascade);
            link.HasOne<Branch>().WithMany().HasForeignKey(item => item.BranchId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Client>(client =>
        {
            client.Property(item => item.Name).HasMaxLength(150).UseCollation(CaseInsensitive);
            client.Property(item => item.TaxId).HasMaxLength(20);
            client.Property(item => item.Contact).HasMaxLength(200);
            client.HasIndex(item => item.Name).IsUnique();
        });

        builder.Entity<AuditEntry>(entry =>
        {
            entry.Property(item => item.Action).HasMaxLength(50);
            entry.Property(item => item.EntityType).HasMaxLength(50);
            entry.Property(item => item.EntityId).HasMaxLength(50);
            entry.Property(item => item.Summary).HasMaxLength(500);
            entry.HasIndex(item => item.OccurredAt);
            entry.HasIndex(item => new { item.EntityType, item.EntityId });
            entry.HasOne(item => item.User).WithMany().OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static AppRole SeedRole(string id, string name, string description) => new()
    {
        Id = Guid.Parse(id),
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
        Description = description,
        ConcurrencyStamp = id
    };
}
