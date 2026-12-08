using System.Linq.Expressions;
using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface IPartRepository
{
    Task<PageResponse<PartResponse>> ListAsync(string? search, int? categoryId, bool? isEnabled, bool lowStock, int page, int pageSize, CancellationToken cancellationToken);
    Task<PartResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<Part?> GetForUpdateAsync(int id, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
    Task<int> CountEnabledAsync(CancellationToken cancellationToken);
    Task AddAsync(Part part, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<int> DeleteAsync(int id, CancellationToken cancellationToken);
    Task<int?> TryChangeStockAsync(int id, int signedQuantity, CancellationToken cancellationToken);
}

public sealed class PartRepository(InventoryDbContext db) : IPartRepository
{
    private static readonly Expression<Func<Part, PartResponse>> ToResponse = part => new PartResponse(part.Id, part.Code, part.Name,
        part.Description, part.CategoryId, part.Category.Name, part.Unit, part.Location, part.MinimumStock, part.Stock, part.IsEnabled,
        part.Stock <= part.MinimumStock);

    public Task<PageResponse<PartResponse>> ListAsync(string? search, int? categoryId, bool? isEnabled, bool lowStock, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Parts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(part => part.Code.Contains(term) || part.Name.Contains(term));
        }
        if (categoryId.HasValue) query = query.Where(part => part.CategoryId == categoryId.Value);
        if (isEnabled.HasValue) query = query.Where(part => part.IsEnabled == isEnabled.Value);
        if (lowStock) query = query.Where(part => part.IsEnabled && part.Stock <= part.MinimumStock);
        return query.OrderBy(part => part.Code).ThenBy(part => part.Id).Select(ToResponse).ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<PartResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Parts.AsNoTracking().Where(part => part.Id == id).Select(ToResponse).SingleOrDefaultAsync(cancellationToken);

    public Task<Part?> GetForUpdateAsync(int id, CancellationToken cancellationToken) =>
        db.Parts.SingleOrDefaultAsync(part => part.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken) => db.Parts.AnyAsync(part => part.Id == id, cancellationToken);

    public Task<int> CountEnabledAsync(CancellationToken cancellationToken) => db.Parts.CountAsync(part => part.IsEnabled, cancellationToken);

    public async Task AddAsync(Part part, CancellationToken cancellationToken)
    {
        db.Parts.Add(part);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public Task<int> DeleteAsync(int id, CancellationToken cancellationToken) =>
        db.Parts.Where(part => part.Id == id).ExecuteDeleteAsync(cancellationToken);

    public async Task<int?> TryChangeStockAsync(int id, int signedQuantity, CancellationToken cancellationToken)
    {
        var part = db.Parts.Where(item => item.Id == id);
        part = signedQuantity < 0
            ? part.Where(item => item.Stock >= -signedQuantity)
            : part.Where(item => item.Stock <= int.MaxValue - signedQuantity);
        var changed = await part.ExecuteUpdateAsync(setters => setters.SetProperty(item => item.Stock, item => item.Stock + signedQuantity), cancellationToken);
        return changed == 0 ? null : await db.Parts.Where(item => item.Id == id).Select(item => item.Stock).SingleAsync(cancellationToken);
    }
}
