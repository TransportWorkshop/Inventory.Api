using Inventory.Data;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Inventory.Services.Catalog;
using Inventory.Services.Fleet;
using Inventory.Services.Stock;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Services;

public interface IDashboardService
{
    Task<DashboardResponse> GetAsync(CancellationToken cancellationToken);
}

public sealed class DashboardService(InventoryDbContext db, IPartService parts, IStockService stock, IWorkOrderService orders) : IDashboardService
{
    private const int Size = 5;

    public async Task<DashboardResponse> GetAsync(CancellationToken cancellationToken) => new(
        await db.Parts.CountAsync(part => part.IsEnabled, cancellationToken),
        await parts.ListAsync(null, null, null, true, 1, Size, cancellationToken),
        await stock.HistoryAsync(null, null, null, 1, Size, cancellationToken),
        await orders.ListAsync(null, WorkOrderStatus.Open, 1, Size, cancellationToken),
        await orders.ListAsync(null, WorkOrderStatus.InProgress, 1, Size, cancellationToken));
}
