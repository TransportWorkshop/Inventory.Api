using Inventory.Data;
using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;

namespace Inventory.Services;

public interface IAuditService
{
    Task<PageResponse<AuditEntryResponse>> ListAsync(string? entityType, string? entityId, int page, int pageSize, CancellationToken cancellationToken);
}

public sealed class AuditLog(IAuditRepository audit, RequestContext request, TimeProvider clock) : IAuditService
{
    public Task<PageResponse<AuditEntryResponse>> ListAsync(string? entityType, string? entityId, int page, int pageSize, CancellationToken cancellationToken) =>
        audit.ListAsync(entityType, entityId, page, pageSize, cancellationToken);

    public Task WriteAsync(string action, string entityType, object entityId, string summary, CancellationToken cancellationToken) =>
        audit.AddAsync(new AuditEntry
        {
            OccurredAt = clock.GetUtcNow(),
            UserId = request.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId.ToString() ?? string.Empty,
            Summary = summary.Length > 500 ? summary[..500] : summary
        }, cancellationToken);
}
