using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;

namespace Inventory.Services.Fleet;

public interface IWorkOrderService
{
    Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, int? clientId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Result<WorkOrderResponse>> CreateAsync(CreateWorkOrderRequest request, Guid userId, CancellationToken cancellationToken);
    Task<Result> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken);
    Task<Result> ChangeStatusAsync(int id, WorkOrderStatus status, Guid userId, CancellationToken cancellationToken);
}

public sealed class WorkOrderService(IWorkOrderRepository orders, IVehicleRepository vehicles, TimeProvider clock, AuditLog audit) : IWorkOrderService
{
    private const string NotFound = "Orden de trabajo no encontrada";

    public Task<PageResponse<WorkOrderResponse>> ListAsync(int? vehicleId, int? clientId, WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken) =>
        orders.ListAsync(vehicleId, clientId, status, page, pageSize, cancellationToken);

    public Task<WorkOrderResponse?> FindAsync(int id, CancellationToken cancellationToken) => orders.FindAsync(id, cancellationToken);

    public async Task<Result<WorkOrderResponse>> CreateAsync(CreateWorkOrderRequest request, Guid userId, CancellationToken cancellationToken)
    {
        if (!await vehicles.IsEnabledAsync(request.VehicleId!.Value, cancellationToken))
        {
            return Result<WorkOrderResponse>.Fail(Result.Conflict("El vehículo no existe o está deshabilitado"));
        }

        var order = new WorkOrder
        {
            VehicleId = request.VehicleId.Value,
            Description = request.Description.Trim(),
            CreatedById = userId,
            CreatedAt = clock.GetUtcNow()
        };
        await orders.AddAsync(order, cancellationToken);
        var created = (await orders.FindAsync(order.Id, cancellationToken))!;
        await audit.WriteAsync("WorkOrder.Created", "WorkOrder", order.Id, $"Orden {order.Id} para {created.VehiclePlate}: {order.Description}", cancellationToken);
        return created;
    }

    public async Task<Result> UpdateAsync(int id, UpdateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        if (await orders.UpdateOpenDescriptionAsync(id, request.Description.Trim(), cancellationToken) > 0)
        {
            await audit.WriteAsync("WorkOrder.Updated", "WorkOrder", id, $"Descripción: {request.Description.Trim()}", cancellationToken);
            return Result.Ok();
        }
        return await orders.ExistsAsync(id, cancellationToken)
            ? Result.Conflict("Una orden cerrada no puede modificarse")
            : Result.NotFound(NotFound);
    }

    public async Task<Result> ChangeStatusAsync(int id, WorkOrderStatus status, Guid userId, CancellationToken cancellationToken)
    {
        WorkOrderStatus? previous = status switch
        {
            WorkOrderStatus.InProgress => WorkOrderStatus.Open,
            WorkOrderStatus.Closed => WorkOrderStatus.InProgress,
            _ => null
        };
        var changed = previous is null ? 0 : await orders.ChangeStatusAsync(id, previous.Value, status, userId, clock.GetUtcNow(), cancellationToken);
        if (changed > 0)
        {
            await audit.WriteAsync("WorkOrder.StatusChanged", "WorkOrder", id, $"{Label(previous!.Value)} a {Label(status)}", cancellationToken);
            return Result.Ok();
        }
        return await orders.ExistsAsync(id, cancellationToken)
            ? Result.Conflict("Transición de estado inválida")
            : Result.NotFound(NotFound);
    }

    private static string Label(WorkOrderStatus status) => status switch
    {
        WorkOrderStatus.Open => "Abierta",
        WorkOrderStatus.InProgress => "En curso",
        _ => "Cerrada"
    };
}
