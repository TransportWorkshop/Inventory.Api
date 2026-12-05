using Inventory.Data;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services;

public enum DatabaseStatus
{
    Ready,
    Unavailable,
    PendingMigrations
}

public interface IDatabaseStatusService
{
    Task<DatabaseStatus> CheckAsync(CancellationToken cancellationToken);
}

public sealed class DatabaseStatusService(InventoryDbContext db) : IDatabaseStatusService
{
    public async Task<DatabaseStatus> CheckAsync(CancellationToken cancellationToken)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken)) return DatabaseStatus.Unavailable;
        return (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any() ? DatabaseStatus.PendingMigrations : DatabaseStatus.Ready;
    }
}
