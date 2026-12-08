using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public sealed record MovementSummary(int PartId, MovementType Type, int Quantity, int? WorkOrderId);

public interface IStockMovementRepository
{
    Task<PageResponse<MovementResponse>> ListAsync(int? partId, MovementType? type, int? workOrderId, int page, int pageSize, CancellationToken cancellationToken);
    Task<MovementResponse> GetAsync(int id, CancellationToken cancellationToken);
    Task<MovementSummary?> FindSummaryAsync(int id, CancellationToken cancellationToken);
    Task<bool> IsReversedAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(StockMovement movement, CancellationToken cancellationToken);
}

public sealed class StockMovementRepository(InventoryDbContext db) : IStockMovementRepository
{
    public Task<PageResponse<MovementResponse>> ListAsync(int? partId, MovementType? type, int? workOrderId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.StockMovements.AsNoTracking();
        if (partId.HasValue) query = query.Where(movement => movement.PartId == partId.Value);
        if (type.HasValue) query = query.Where(movement => movement.Type == type.Value);
        if (workOrderId.HasValue) query = query.Where(movement => movement.WorkOrderId == workOrderId.Value);
        return Project(query.OrderByDescending(movement => movement.CreatedAt).ThenByDescending(movement => movement.Id))
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<MovementResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        Project(db.StockMovements.AsNoTracking().Where(movement => movement.Id == id)).SingleAsync(cancellationToken);

    public Task<MovementSummary?> FindSummaryAsync(int id, CancellationToken cancellationToken) =>
        db.StockMovements.AsNoTracking().Where(movement => movement.Id == id)
            .Select(movement => new MovementSummary(movement.PartId, movement.Type, movement.Quantity, movement.WorkOrderId))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsReversedAsync(int id, CancellationToken cancellationToken) =>
        db.StockMovements.AnyAsync(movement => movement.ReversesId == id, cancellationToken);

    public async Task AddAsync(StockMovement movement, CancellationToken cancellationToken)
    {
        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<MovementResponse> Project(IQueryable<StockMovement> query) =>
        query.Select(movement => new MovementResponse(movement.Id, movement.PartId, movement.Part.Code, movement.Part.Name, movement.Type,
            movement.Quantity, movement.StockAfter, movement.Reason, movement.WorkOrderId, movement.ReversesId,
            db.StockMovements.Any(reversal => reversal.ReversesId == movement.Id), movement.User.DisplayName, movement.CreatedAt));
}
