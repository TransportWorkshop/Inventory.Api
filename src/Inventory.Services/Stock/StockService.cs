using Inventory.Data.Repositories;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services.Stock;

public interface IStockService
{
    Task<PageResponse<MovementResponse>> HistoryAsync(int? partId, MovementType? type, int? workOrderId, int page, int pageSize, CancellationToken cancellationToken);
    Task<Result<MovementResponse>> RegisterAsync(int partId, MovementRequest request, Guid userId, CancellationToken cancellationToken);
    Task<Result<MovementResponse>> ReverseAsync(int movementId, string reason, Guid userId, CancellationToken cancellationToken);
}

public sealed class StockService(IDatabaseRepository database, IStockMovementRepository movements, IPartRepository parts,
    IWorkOrderRepository orders, TimeProvider clock) : IStockService
{
    private const string AlreadyReversed = "El movimiento ya fue revertido";

    public Task<PageResponse<MovementResponse>> HistoryAsync(int? partId, MovementType? type, int? workOrderId, int page, int pageSize, CancellationToken cancellationToken) =>
        movements.ListAsync(partId, type, workOrderId, page, pageSize, cancellationToken);

    public async Task<Result<MovementResponse>> RegisterAsync(int partId, MovementRequest request, Guid userId, CancellationToken cancellationToken)
    {
        var type = request.Type!.Value;
        var quantity = request.Quantity!.Value;
        var invalid = Validate(type, quantity, request.WorkOrderId);
        if (invalid is not null) return Result<MovementResponse>.Fail(Result.Invalid(invalid));

        await using var transaction = await database.BeginTransactionAsync(cancellationToken);
        if (request.WorkOrderId is { } workOrderId && !await orders.LockAsync(workOrderId, onlyIfNotClosed: true, cancellationToken))
        {
            return Result<MovementResponse>.Fail(Result.Conflict("La orden de trabajo no existe o está cerrada"));
        }

        var signedQuantity = type == MovementType.Exit ? -quantity : quantity;
        var stockAfter = await parts.TryChangeStockAsync(partId, signedQuantity, cancellationToken);
        if (stockAfter is null)
        {
            return Result<MovementResponse>.Fail(await parts.ExistsAsync(partId, cancellationToken)
                ? Result.Conflict("Stock insuficiente para registrar el movimiento")
                : Result.NotFound("Repuesto no encontrado"));
        }

        var movement = new StockMovement
        {
            PartId = partId,
            Type = type,
            Quantity = signedQuantity,
            StockAfter = stockAfter.Value,
            Reason = request.Reason.Trim(),
            WorkOrderId = request.WorkOrderId,
            UserId = userId,
            CreatedAt = clock.GetUtcNow()
        };
        await movements.AddAsync(movement, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await movements.GetAsync(movement.Id, cancellationToken);
    }

    public async Task<Result<MovementResponse>> ReverseAsync(int movementId, string reason, Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.BeginTransactionAsync(cancellationToken);
        var original = await movements.FindSummaryAsync(movementId, cancellationToken);
        if (original is null) return Result<MovementResponse>.Fail(Result.NotFound("Movimiento no encontrado"));
        if (original.Type == MovementType.Reversal) return Result<MovementResponse>.Fail(Result.Conflict("Una reversión no puede revertirse"));
        if (await movements.IsReversedAsync(movementId, cancellationToken)) return Result<MovementResponse>.Fail(Result.Conflict(AlreadyReversed));

        if (original.WorkOrderId is { } workOrderId) await orders.LockAsync(workOrderId, onlyIfNotClosed: false, cancellationToken);

        var stockAfter = await parts.TryChangeStockAsync(original.PartId, -original.Quantity, cancellationToken);
        if (stockAfter is null) return Result<MovementResponse>.Fail(Result.Conflict("Stock insuficiente para revertir el movimiento"));

        var reversal = new StockMovement
        {
            PartId = original.PartId,
            Type = MovementType.Reversal,
            Quantity = -original.Quantity,
            StockAfter = stockAfter.Value,
            Reason = reason.Trim(),
            WorkOrderId = original.WorkOrderId,
            ReversesId = movementId,
            UserId = userId,
            CreatedAt = clock.GetUtcNow()
        };
        try
        {
            await movements.AddAsync(reversal, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<MovementResponse>.Fail(Result.Conflict(AlreadyReversed));
        }
        await transaction.CommitAsync(cancellationToken);
        return await movements.GetAsync(reversal.Id, cancellationToken);
    }

    private static string? Validate(MovementType type, int quantity, int? workOrderId) => type switch
    {
        MovementType.Reversal => "Las reversiones se registran desde el movimiento original",
        MovementType.Adjustment when quantity == 0 => "El ajuste debe tener una cantidad distinta de cero",
        MovementType.Entry or MovementType.Exit when quantity <= 0 => "La cantidad debe ser mayor que cero",
        MovementType.Exit when workOrderId is null => "Las salidas requieren una orden de trabajo",
        not MovementType.Exit when workOrderId is not null => "Solo las salidas se vinculan a una orden de trabajo",
        _ => null
    };
}
