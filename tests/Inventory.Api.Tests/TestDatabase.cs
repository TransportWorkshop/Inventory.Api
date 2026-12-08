using Inventory.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Api.Tests;

public sealed class TestDatabase : IAsyncLifetime
{
    private const string DefaultServer = "Server=(localdb)\\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    public string ConnectionString { get; } = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("INVENTORY_TEST_SQLSERVER") ?? DefaultServer)
    {
        InitialCatalog = $"InventoryTests_{Guid.NewGuid():N}"
    }.ConnectionString;

    public InventoryDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(ConnectionString).Options,
            new RequestContext { BranchId = InventoryDbContext.InitialBranchId });

    public async ValueTask InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = CreateContext();
        SqlConnection.ClearAllPools();
        await db.Database.EnsureDeletedAsync();
    }
}
