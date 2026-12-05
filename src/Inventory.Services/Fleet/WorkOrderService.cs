using System.Linq.Expressions;
using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Fleet;

public interface IWorkOrderService
{
    Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<WorkOrderResponse>> CreateAsync(CreateWorkOrderRequest request, Guid userId, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken);
    Task<Result> ChangeStatusAsync(int id, WorkOrderStatus status, CancellationToken cancellationToken);
}

public sealed class WorkOrderService(InventoryDbContext db, TimeProvider clock) : IWorkOrderService
{
    private const string NotFound = "Orden de trabajo no encontrada";

    private static readonly Expression<Func<WorkOrder, WorkOrderResponse>> ToResponse = order => new WorkOrderResponse(order.Id,
        order.VehicleId, order.Vehicle.Plate, order.Description, order.Status, order.CreatedBy.DisplayName, order.CreatedAt);

    public Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.WorkOrders.AsNoTracking();
        if (vehicleId.HasValue) query = query.Where(order => order.VehicleId == vehicleId.Value);
        if (status.HasValue) query = query.Where(order => order.Status == status.Value);
        return query.OrderByDescending(order => order.CreatedAt).ThenByDescending(order => order.Id).Select(ToResponse)
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.WorkOrders.AsNoTracking().Where(order => order.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public async Task<Result<WorkOrderResponse>> CreateAsync(CreateWorkOrderRequest request, Guid userId, CancellationToken cancellationToken)
    {
        if (!await db.Vehicles.AnyAsync(vehicle => vehicle.Id == request.VehicleId && vehicle.IsEnabled, cancellationToken))
        {
            return Result<WorkOrderResponse>.Fail(Result.Conflict("El vehículo no existe o está deshabilitado"));
        }

        var order = new WorkOrder
        {
            VehicleId = request.VehicleId!.Value,
            Description = request.Description.Trim(),
            CreatedById = userId,
            CreatedAt = clock.GetUtcNow()
        };
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        return (await FindAsync(order.Id, cancellationToken))!;
    }

    public async Task<Result> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var description = request.Description.Trim();
        var changed = await db.WorkOrders.Where(order => order.Id == id && order.Status != WorkOrderStatus.Closed)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Description, description), cancellationToken);
        if (changed > 0) return Result.Ok();
        return await db.WorkOrders.AnyAsync(order => order.Id == id, cancellationToken)
            ? Result.Conflict("Una orden cerrada no puede modificarse")
            : Result.NotFound(NotFound);
    }

    public async Task<Result> ChangeStatusAsync(int id, WorkOrderStatus status, CancellationToken cancellationToken)
    {
        WorkOrderStatus? previous = status switch
        {
            WorkOrderStatus.InProgress => WorkOrderStatus.Open,
            WorkOrderStatus.Closed => WorkOrderStatus.InProgress,
            _ => null
        };
        var changed = previous is null ? 0 : await db.WorkOrders.Where(order => order.Id == id && order.Status == previous)
            .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.Status, status), cancellationToken);
        if (changed > 0) return Result.Ok();
        return await db.WorkOrders.AnyAsync(order => order.Id == id, cancellationToken)
            ? Result.Conflict("Transición de estado inválida")
            : Result.NotFound(NotFound);
    }
}
