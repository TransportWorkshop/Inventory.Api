using Inventory.Data.Repositories;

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

public sealed class DatabaseStatusService(IDatabaseRepository database) : IDatabaseStatusService
{
    public async Task<DatabaseStatus> CheckAsync(CancellationToken cancellationToken)
    {
        if (!await database.CanConnectAsync(cancellationToken)) return DatabaseStatus.Unavailable;
        return await database.HasPendingMigrationsAsync(cancellationToken) ? DatabaseStatus.PendingMigrations : DatabaseStatus.Ready;
    }
}
