using System.Linq.Expressions;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IWorkOrderRepository
{
    Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, int? clientId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(WorkOrder order, CancellationToken cancellationToken);
    Task<int> UpdateOpenDescriptionAsync(int id, string description, CancellationToken cancellationToken);
    Task<int> ChangeStatusAsync(int id, WorkOrderStatus from, WorkOrderStatus to, Guid userId, DateTimeOffset at, CancellationToken cancellationToken);
    Task<bool> LockAsync(int id, bool onlyIfNotClosed, CancellationToken cancellationToken);
}

public sealed class WorkOrderRepository(InventoryDbContext db) : IWorkOrderRepository
{
    private static readonly Expression<Func<WorkOrder, WorkOrderResponse>> ToResponse = order => new WorkOrderResponse(order.Id,
        order.VehicleId, order.Vehicle.Plate, order.Description, order.Status, order.CreatedBy.DisplayName, order.CreatedAt,
        order.ClosedBy == null ? null : order.ClosedBy.DisplayName, order.ClosedAt, order.Vehicle.Client == null ? null : order.Vehicle.Client.Name,
        order.StartedById, order.StartedBy == null ? null : order.StartedBy.DisplayName, order.StartedAt);

    public Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, int? clientId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.WorkOrders.AsNoTracking();
        if (vehicleId.HasValue) query = query.Where(order => order.VehicleId == vehicleId.Value);
        if (clientId.HasValue) query = query.Where(order => order.Vehicle.ClientId == clientId.Value);
        if (status.HasValue) query = query.Where(order => order.Status == status.Value);
        return query.OrderByDescending(order => order.CreatedAt).ThenByDescending(order => order.Id).Select(ToResponse)
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking().Where(order => order.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken) => db.WorkOrders.AnyAsync(order => order.Id == id, cancellationToken);

    public async Task AddAsync(WorkOrder order, CancellationToken cancellationToken)
    {
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> UpdateOpenDescriptionAsync(int id, string description, CancellationToken cancellationToken) =>
        db.WorkOrders.Where(order => order.Id == id && order.Status != WorkOrderStatus.Closed)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Description, description), cancellationToken);

    public Task<int> ChangeStatusAsync(int id, WorkOrderStatus from, WorkOrderStatus to, Guid userId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        var query = db.WorkOrders.Where(order => order.Id == id && order.Status == from);
        return to == WorkOrderStatus.Closed
            ? query.ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, to)
                .SetProperty(order => order.ClosedById, userId).SetProperty(order => order.ClosedAt, at), cancellationToken)
            : query.ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, to)
                .SetProperty(order => order.StartedById, userId).SetProperty(order => order.StartedAt, at), cancellationToken);
    }

    public async Task<bool> LockAsync(int id, bool onlyIfNotClosed, CancellationToken cancellationToken)
    {
        var query = db.WorkOrders.Where(order => order.Id == id);
        if (onlyIfNotClosed) query = query.Where(order => order.Status != WorkOrderStatus.Closed);
        var locked = await query.ExecuteUpdateAsync(setters => setters.SetProperty(order => order.MovementCount, order => order.MovementCount + 1), cancellationToken);
        return locked > 0;
    }
}
