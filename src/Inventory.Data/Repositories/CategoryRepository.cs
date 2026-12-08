using Inventory.Entities;
using Inventory.Entities.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Inventory.Data.Repositories;

public interface ICategoryRepository
{
    Task<PageResponse<CategoryResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken);
    Task<CategoryResponse?> FindAsync(int id, CancellationToken cancellationToken);
    Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken);
    Task AddAsync(Category category, CancellationToken cancellationToken);
    Task<int> RenameAsync(int id, string name, CancellationToken cancellationToken);
    Task<int> SetEnabledAsync(int id, bool isEnabled, CancellationToken cancellationToken);
}

public sealed class CategoryRepository(InventoryDbContext db) : ICategoryRepository
{
    public Task<PageResponse<CategoryResponse>> ListAsync(string? search, bool? isEnabled, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(category => category.Name.Contains(search.Trim()));
        if (isEnabled.HasValue) query = query.Where(category => category.IsEnabled == isEnabled.Value);
        return query.OrderBy(category => category.Name).ThenBy(category => category.Id)
            .Select(category => new CategoryResponse(category.Id, category.Name, category.IsEnabled))
            .ToPageAsync(page, pageSize, cancellationToken);
    }

    public Task<CategoryResponse?> FindAsync(int id, CancellationToken cancellationToken) =>
        db.Categories.AsNoTracking().Where(category => category.Id == id)
            .Select(category => new CategoryResponse(category.Id, category.Name, category.IsEnabled))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> IsEnabledAsync(int id, CancellationToken cancellationToken) =>
        db.Categories.AnyAsync(category => category.Id == id && category.IsEnabled, cancellationToken);

    public async Task AddAsync(Category category, CancellationToken cancellationToken)
    {
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> RenameAsync(int id, string name, CancellationToken cancellationToken) =>
        db.Categories.Where(category => category.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(category => category.Name, name), cancellationToken);

    public Task<int> SetEnabledAsync(int id, bool isEnabled, CancellationToken cancellationToken) =>
        db.Categories.Where(category => category.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(category => category.IsEnabled, isEnabled), cancellationToken);
}
