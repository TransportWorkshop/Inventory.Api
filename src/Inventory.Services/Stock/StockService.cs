using Inventory.Data;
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

public sealed class StockService(InventoryDbContext db, TimeProvider clock) : IStockService
{
    private const string PartNotFound = "Repuesto no encontrado";

    public Task<PageResponse<MovementResponse>> HistoryAsync(int? partId, MovementType? type, int? workOrderId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.StockMovements.AsNoTracking();
        if (partId.HasValue) query = query.Where(movement => movement.PartId == partId.Value);
        if (type.HasValue) query = query.Where(movement => movement.Type == type.Value);
        if (workOrderId.HasValue) query = query.Where(movement => movement.WorkOrderId == workOrderId.Value);
        return Project(query.OrderByDescending(movement => movement.CreatedAt).ThenByDescending(movement => movement.Id))
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public async Task<Result<MovementResponse>> RegisterAsync(int partId, MovementRequest request, Guid userId, CancellationToken cancellationToken)
    {
        var type = request.Type!.Value;
        var quantity = request.Quantity!.Value;
        var invalid = Validate(type, quantity, request.WorkOrderId);
        if (invalid is not null) return Result<MovementResponse>.Fail(Result.Invalid(invalid));

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (request.WorkOrderId is { } workOrderId)
        {
            var lockedOrders = await db.WorkOrders.Where(order => order.Id == workOrderId && order.Status != WorkOrderStatus.Closed)
                .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.MovementCount, order => order.MovementCount + 1), cancellationToken);
            if (lockedOrders == 0) return Result<MovementResponse>.Fail(Result.Conflict("La orden de trabajo no existe o está cerrada"));
        }

        var signedQuantity = type == MovementType.Exit ? -quantity : quantity;
        var stockAfter = await ApplyStockAsync(partId, signedQuantity, cancellationToken);
        if (stockAfter is null)
        {
            return Result<MovementResponse>.Fail(await db.Parts.AnyAsync(part => part.Id == partId, cancellationToken)
                ? Result.Conflict("Stock insuficiente para registrar el movimiento")
                : Result.NotFound(PartNotFound));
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
        db.StockMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await FindAsync(movement.Id, cancellationToken);
    }

    public async Task<Result<MovementResponse>> ReverseAsync(int movementId, string reason, Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var original = await db.StockMovements.AsNoTracking().Where(movement => movement.Id == movementId)
            .Select(movement => new { movement.PartId, movement.Type, movement.Quantity, movement.WorkOrderId })
            .SingleOrDefaultAsync(cancellationToken);
        if (original is null) return Result<MovementResponse>.Fail(Result.NotFound("Movimiento no encontrado"));
        if (original.Type == MovementType.Reversal) return Result<MovementResponse>.Fail(Result.Conflict("Una reversión no puede revertirse"));
        if (await db.StockMovements.AnyAsync(movement => movement.ReversesId == movementId, cancellationToken))
        {
            return Result<MovementResponse>.Fail(Result.Conflict("El movimiento ya fue revertido"));
        }

        if (original.WorkOrderId is { } workOrderId)
        {
            await db.WorkOrders.Where(order => order.Id == workOrderId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(order => order.MovementCount, order => order.MovementCount + 1), cancellationToken);
        }

        var stockAfter = await ApplyStockAsync(original.PartId, -original.Quantity, cancellationToken);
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
        db.StockMovements.Add(reversal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            return Result<MovementResponse>.Fail(Result.Conflict("El movimiento ya fue revertido"));
        }
        await transaction.CommitAsync(cancellationToken);
        return await FindAsync(reversal.Id, cancellationToken);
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

    private async Task<int?> ApplyStockAsync(int partId, int signedQuantity, CancellationToken cancellationToken)
    {
        var part = db.Parts.Where(item => item.Id == partId);
        part = signedQuantity < 0
            ? part.Where(item => item.Stock >= -signedQuantity)
            : part.Where(item => item.Stock <= int.MaxValue - signedQuantity);
        var changed = await part.ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Stock, item => item.Stock + signedQuantity), cancellationToken);
        return changed == 0 ? null : await db.Parts.Where(item => item.Id == partId).Select(item => item.Stock).SingleAsync(cancellationToken);
    }

    private async Task<Result<MovementResponse>> FindAsync(int id, CancellationToken cancellationToken) =>
        await Project(db.StockMovements.AsNoTracking().Where(movement => movement.Id == id)).SingleAsync(cancellationToken);

    private IQueryable<MovementResponse> Project(IQueryable<StockMovement> query) =>
        query.Select(movement => new MovementResponse(movement.Id, movement.PartId, movement.Part.Code, movement.Part.Name, movement.Type,
            movement.Quantity, movement.StockAfter, movement.Reason, movement.WorkOrderId, movement.ReversesId,
            db.StockMovements.Any(reversal => reversal.ReversesId == movement.Id), movement.User.DisplayName, movement.CreatedAt));
}
