using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IAuditRepository
{
    Task AddAsync(AuditEntry entry, CancellationToken cancellationToken);
    Task<PageResponse<AuditEntryResponse>> ListAsync(string? entityType, string? entityId, int page, int pageSize, CancellationToken cancellationToken);
}

public sealed class AuditRepository(InventoryDbContext db) : IAuditRepository
{
    public async Task AddAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        db.AuditEntries.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<PageResponse<AuditEntryResponse>> ListAsync(string? entityType, string? entityId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(entry => entry.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(entityId)) query = query.Where(entry => entry.EntityId == entityId);
        return query.OrderByDescending(entry => entry.OccurredAt).ThenByDescending(entry => entry.Id)
            .Select(entry => new AuditEntryResponse(entry.Id, entry.OccurredAt, entry.User == null ? "Sistema" : entry.User.DisplayName,
                entry.Action, entry.EntityType, entry.EntityId, entry.Summary))
            .ToPageAsync(page, pageSize, cancellationToken);
    }
}
